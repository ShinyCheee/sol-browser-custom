using System.Runtime.InteropServices;
using System.Text.Json;
using Browser.Core;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace Browser.App;

public sealed partial class BrowserController
{
    private bool ExecuteCommands1(Command c)
    {
        var id = c.Id ?? "";
        switch (c.Type)
        {
            case "settings.set":
                if (id == "videoQuality")
                {
                    if (c.Index is not { } quality || !VideoQualitySelection.Preferences.Contains(quality)) return true;
                    _settings.VideoQuality = quality;
                    JsonFileStore.Save(AppPaths.Settings, _settings);
                    if (_settingsOpen) _popup.Post(SettingsJson());
                    return true;
                }
                if (id == "fanTrigger")
                {
                    if (c.Index is not (0 or 1 or 2)) return true;
                    _settings.FanTrigger = c.Index.Value;
                    _settings.FanTriggerDefaultsVersion = 1;
                    JsonFileStore.Save(AppPaths.Settings, _settings);
                    _pages.ApplySettings(); _bridge.BroadcastTheme();
                    if (_settingsOpen) _popup.Post(SettingsJson());
                    return true;
                }
                if (id == "wallpaperCustom") { _window.DispatcherQueue.TryEnqueue(() => _ = PickWallpaperAsync()); return true; }
                if (id == "aiModel")
                {
                    // 0 : automatique ; n : n-ième modèle de la liste proposée au compte.
                    var models = _chatGpt.Models;
                    if (c.Index is not { } choice || choice < 0 || choice > models.Count) return true;
                    _settings.SolAiChatModel = _chatGpt.PreferredModel = choice == 0 ? "" : models[choice - 1].Slug;
                    JsonFileStore.Save(AppPaths.Settings, _settings); PublishAiSettings(); return true;
                }
                if (id == "aiCategories") { if (c.Index is 0 or 1) SetAiCategories(c.Index == 1); return true; }
                if (id == "aiAutoApproveActions") { if (c.Index is 0 or 1) SetAiAutoApproveActions(c.Index == 1); return true; }
                if (id is "aiTone" or "aiLength")
                {
                    if (c.Index is not (0 or 1 or 2)) return true;
                    if (id == "aiTone") _settings.SolAiTone = c.Index.Value;
                    else _settings.SolAiLength = c.Index.Value;
                    JsonFileStore.Save(AppPaths.Settings, _settings);
                    if (_settingsOpen) _popup.Post(SettingsJson());
                    return true;
                }
                if (id == "spelling")
                {
                    if (c.Index is not (0 or 1 or 2 or 3)) return true;
                    _settings.Spelling = c.Index.Value;
                    JsonFileStore.Save(AppPaths.Settings, _settings);
                    _pages.ApplySettings();
                    if (_settingsOpen) _popup.Post(SettingsJson());
                    return true;
                }
                if (id == "spellingOnline")
                {
                    _settings.SpellingOnline = c.Index == 1;
                    JsonFileStore.Save(AppPaths.Settings, _settings);
                    if (_settingsOpen) _popup.Post(SettingsJson());
                    return true;
                }
                if (id == "uiScale")
                {
                    if (c.Index is not (0 or 1 or 2 or 3 or 4)) return true;
                    // Les trois premiers indices restent compatibles avec les commandes existantes.
                    _settings.UiScale = new[] { 1d, 0.9, 0.8, 0.95, 0.85 }[c.Index.Value];
                    JsonFileStore.Save(AppPaths.Settings, _settings);
                    InterfaceScaleChanged?.Invoke();
                    _bridge.BroadcastTheme();
                    _popup.Rescale();
                    if (_paletteItems is not null) _popup.Post(PaletteJson());
                    if (_settingsOpen) _popup.Post(SettingsJson());
                    return true;
                }
                if (id == "theme") SetTheme(c.Index!.Value);
                else if (id == "pageScheme") SetPageScheme(c.Index!.Value);
                else if (id == "language") SetLanguage(c.Index!.Value);
                else if (id == "font") SetFont(c.Index!.Value);
                else if (id == "wallpaper") SetWallpaper(c.Index!.Value);
                else if (id == "wallpaperDaily") SetWallpaperDaily(c.Index != 0);
                else if (id == "engine") SetEngine(c.Index!.Value);
                else SetSetting(id, c.Index != 0);
                return true;
            case "settings.text": if (id == "home") SetHomePage(c.Input!); return true;
            case "dock.ready": _dock.Ready(); return true;
            case "dock.size":
                if (!_dockShown && (_updateDismissed || Program.Update is null)) return true;
                _dock.SetSize(c.Width!.Value, c.Height!.Value);
                return true;
            case "shortcut.menu": OpenShortcutMenu(c.Index!.Value, c.X!.Value, c.Y!.Value); return true;
            case "shortcut.update": UpdateShortcut(id, c.Title!, c.Input!); break;
            case "shortcut.open": OpenShortcut(c.Index!.Value); break;
            case "network.toggle": ToggleNetwork(); return true;
            case "devtools.open": OpenDevTools(); return true;
            case "network.pause" or "network.preserve":
                if (_network.Shown == id && c.Index is 0 or 1) _network.Configure(id, c.Type == "network.pause" ? "pause" : "preserve", c.Index == 1);
                return true;
            case "network.export": if (_network.Shown == id) _ = ExportNetworkAsync(id); return true;
            // Le panneau vient d'être créé : il reçoit les couleurs de la page (envoyées avant qu'il n'écoute), puis sa liste.
            case "network.ready": _bridge.BroadcastTheme(); _network.Post(); return true;
            case "network.clear": if (_network.Shown is { } listed) _network.Clear(listed); return true;
            case "network.replay": if (_network.Shown == id) _ = _network.ReplayAsync(id, c.Input!); return true;
            case "network.cancel": if (_network.Shown == id) _network.CancelReplay(id); return true;
            case "network.mock" or "network.unmock":
                if (_network.Shown == id && _pages.CoreOf(id) is { } mockCore) _ = _network.MockAsync(id, mockCore, c.Type == "network.mock" ? c.Input : null);
                return true;
            case "network.detail":
                if (_network.Shown is { } inspected && _pages.CoreOf(inspected) is { } inspectedCore) _ = _network.PostDetailAsync(inspected, inspectedCore, id);
                return true;
            case "welcome.open": HidePopup(); _ = _welcome.ShowAsync(); return true;
            case "welcome.ready": PostWelcome(); return true;
            case "welcome.name":
                _settings.ProfileName = new string(c.Title!.Where(ch => !char.IsControl(ch)).ToArray()).Trim() is { Length: <= 40 } name ? name : "";
                JsonFileStore.Save(AppPaths.Settings, _settings);
                Refresh();
                return true;
            case "welcome.done":
                _settings.Onboarded = true;
                JsonFileStore.Save(AppPaths.Settings, _settings);
                _welcome.Hide();
                Refresh();
                return true;
            case "import.run": _ = ImportAsync(id, c.Query!); return true;
            case "import.csv": _ = ImportCsvAsync(fromSettings: c.Id == "settings"); return true;
            case "extensions.open": _ = OpenExtensionsAsync(); return true;
            case "extension.add": _ = AddExtensionAsync(id); return true;
            case "extension.folder": _ = AddExtensionFolderAsync(); return true;
            case "extension.devmode":
                _settings.ExtensionDeveloperMode = !_settings.ExtensionDeveloperMode;
                JsonFileStore.Save(AppPaths.Settings, _settings);
                _ = RefreshExtensionsAsync();
                return true;
            case "extension.store":
                HidePopup(); Open("https://chromewebstore.google.com/"); break;
            case "extension.addons":
                HidePopup(); Open("https://microsoftedge.microsoft.com/addons/Microsoft-Edge-Extensions-Home"); break;
            case "extension.current":
                if (_tabs.ActiveId is { } storeTab && _pages.CoreOf(storeTab) is { } storeCore)
                    _ = StoreExtension(storeCore.Source) is { } shownId && _installedExtensions.Contains(shownId) ? OpenExtensionsAsync() : InstallStoreExtensionAsync(storeCore.Source);
                return true;
            case "extensions.update": _ = UpdateExtensionsAsync(manual: true); return true;
            case "extension.update": if (ExtensionCatalog.IsId(id) && _extensionUpdates.ContainsKey(id)) _ = OfferStoreExtensionAsync(id, ExtensionCatalog.IsEdgeStore(ExtensionFolder(id))); return true;
            case "extension.install": _ = InstallStoreExtensionAsync(c.Title!); return true;
            case "extension.confirm": _ = ConfirmStoreExtensionAsync(id); return true;
            case "extension.pin": _ = PinExtensionAsync(id); return true;
            case "extension.reload": _ = ReloadExtensionAsync(id); return true;
            case "extension.options":
                if (ExtensionCatalog.IsId(id) && ExtensionCatalog.Read(ExtensionFolder(id), id)?.Options is { } options)
                { HidePopup(); Open($"chrome-extension://{id}/{options.TrimStart('/')}"); } break;
            case "extension.toggle": _ = ChangeExtensionAsync(id, remove: false); return true;
            case "extension.remove": _ = ChangeExtensionAsync(id, remove: true); return true;
            case "extensions.menu": _ = OpenExtensionsMenuAsync(c.X!.Value, c.Y!.Value); return true;
            case "extension.show" or "extension.inspect":
                if (ExtensionCatalog.IsId(id) && ExtensionCatalog.Read(ExtensionFolder(id), id) is { } shownExtension)
                {
                    HidePopup();
                    ShowExtension(shownExtension, c.X ?? (_window.Content is FrameworkElement root ? root.ActualWidth - 14 : 1200), c.Y ?? Scaled(58), inspect: c.Type == "extension.inspect");
                    break;
                }
                return true;
            case "update.later": _updateDismissed = true; UpdateDock(); return true;
            case "update.check": _updateDismissed = false; _ = Program.CheckForUpdateAsync(); return true;
            case "update.restart":
                if (Program.Update is not { Ready: true }) return true;
                FlushSessionSave();
                CloseVoice(release: true);
                JsonFileStore.Save(AppPaths.Settings, _settings);
                Program.RestartToUpdate();
                return true;
            case "backup.export": AskBackupKey(export: true); return true;
            case "backup.export.key": _ = ExportBackupAsync(c.Title!); return true;
            case "backup.import": _ = PickBackupAsync(); return true;
            case "backup.restore": RestoreBackup(c.Title!); return true;
            case "device.compare": SetComparison(id, c.Query!); return true;
            case "device.rotate": _pages.RotateDevice(id); return true;
            case "device.set": _pages.SetDevice(id, c.Query!.Length == 0 ? null : c.Query); HidePopup(); return true;
            case "tab.menu": OpenTabMenu(id, c.X!.Value, c.Y!.Value); return true;
            case "session.menu": OpenSessionMenu(id, c.X!.Value, c.Y!.Value); return true;
            case "session.set": ChangeSession(id, c.Query!); return true;
            case "session.new": AskName(T("Nouvelle session", "New session"), T("Elle part avec vos connexions actuelles, puis garde les siennes : un autre compte ici ne déconnecte pas les autres onglets.", "It starts with your current sign-ins, then keeps its own: another account here does not sign out other tabs."), T("Nom de la session", "Session name"), T("Créer", "Create"), "", "session.create", id); return true;
            case "session.create":
                var sessionTab = _tabs.Tabs.FirstOrDefault(t => t.Id == (id.Length > 0 ? id : _tabs.ActiveId));
                if (sessionTab is { Private: false } && TabSessions.SiteOf(sessionTab.Url) is { } sessionSite && _sessions.Create(c.Title!, sessionSite) is { } created)
                    _ = StartSessionAsync(sessionTab.Id, created);
                else Notice(T("Session non créée", "Session not created"), T("Ouvrez d’abord un site, puis utilisez un nom et au maximum 30 sessions.", "Open a site first, then use a name and at most 30 sessions."));
                return true;
            case "session.rename":
                _sessions.Rename(id, c.Title!); HidePopup(); Refresh(); return true;
            case "session.detach": DetachSession(id); return true;
            case "session.delete": _ = DeleteSessionAsync(id); return true;
            case "permission.answer": AnswerPermission(c.Index != 0); return true;
            case "permissions.forget": _ = ForgetPermissionsAsync(id); return true;
            case "permissions.clear": _ = ForgetPermissionsAsync(null); return true;
            case "site-data.clear": if (_settingsOpen) _ = ClearSiteDataAsync(); return true;
            case "site.reset": _ = ResetSiteAsync(); return true;
            case "profile.menu": OpenProfileMenu(c.X!.Value, c.Y!.Value); return true;
            case "profile.new": AskProfileName(); return true;
            case "profile.create": SwitchProfile(Profiles.Create(AppPaths.BaseDir, c.Title!)); return true;
            case "profile.edit":
                if (id != Profiles.Default && Profiles.List(AppPaths.BaseDir).Contains(id))
                    AskName(T("Renommer le profil", "Rename profile"), "", T("Nom du profil", "Profile name"), T("Renommer", "Rename"), Profiles.NameOf(AppPaths.BaseDir, id), "profile.rename", id);
                return true;
            default: return false;
        }
        HidePopup(); Refresh();
        return true;
    }
}
