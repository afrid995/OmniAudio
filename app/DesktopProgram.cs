using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;

namespace OmniAudio
{
    internal static class DesktopProgram
    {
        private const string InstanceMutexName = "Local\\OmniAudio-Desktop-SingleInstance";
        internal const string ActivateEventName = "Local\\OmniAudio-Desktop-Activate";

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 2 && args[0] == "--engine") return WorkerHost.Run(args[1]).GetAwaiter().GetResult();
                if (args.Length == 1 && args[0] == "--self-test") return DesktopTests();
                string captureDir = args.Length == 2 && args[0] == "--capture-ui" ? args[1] : null;
                bool smoke = args.Length == 1 && args[0] == "--smoke-test" || captureDir != null;
                Mutex singleInstance = null;
                bool ownsInstance = true;
                if (!smoke)
                {
                    singleInstance = new Mutex(true, InstanceMutexName, out ownsInstance);
                    if (!ownsInstance)
                    {
                        SignalExistingInstance();
                        singleInstance.Dispose();
                        return 0;
                    }
                    WorkerBridge.CleanupOrphanWorkers();
                }
                try
                {
                    // Avoid loading ~190 MB of D3D9on12/GPU shader compiler DLLs for a static 2D audio utility.
                    System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
                    Application app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                    MainWindow window = new MainWindow(smoke, captureDir);
                    app.Run(window);
                    return 0;
                }
                finally
                {
                    if (singleInstance != null)
                    {
                        if (ownsInstance) { try { singleInstance.ReleaseMutex(); } catch (ApplicationException) { } }
                        singleInstance.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                if (args.Length > 0) { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "last-error.txt"), ex.ToString()); return 1; }
                MessageBox.Show(ex.Message, "OmniAudio could not start", MessageBoxButton.OK, MessageBoxImage.Error); return 1;
            }
        }
        private static void SignalExistingInstance()
        {
            try
            {
                using (EventWaitHandle activate = EventWaitHandle.OpenExisting(ActivateEventName))
                    activate.Set();
            }
            catch (WaitHandleCannotBeOpenedException) { }
            catch (UnauthorizedAccessException) { }
        }
        private static int DesktopTests()
        {
            int code = SelfTests.Run();
            string folder = Path.Combine(Path.GetTempPath(), "OmniAudio-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "profiles.json");
            try
            {
                Profile profile = new Profile { Name = "Roundtrip", Source = "source", Master = 43 };
                profile.Outputs.Add(new SavedOutput { Id = "output", Selected = true, Delay = 123, Muted = true, EqLow = -3, EqMid = 4, EqHigh = 6 });
                ProfileStore.Save(path, new System.Collections.Generic.List<Profile> { profile });
                Profile loaded = ProfileStore.Read(path)[0];
                if (loaded.Master != 43 || loaded.Outputs[0].Delay != 123 || !loaded.Outputs[0].Muted || loaded.Outputs[0].EqLow != -3 || loaded.Outputs[0].EqHigh != 6) throw new Exception("Profile roundtrip failed");
                WorkerHost.Configuration(loaded);
                File.WriteAllText(path, "[null]");
                bool rejected = false; try { ProfileStore.Read(path); } catch (InvalidDataException) { rejected = true; }
                if (!rejected) throw new Exception("Malformed profile accepted");
                loaded.Outputs[0].EqLow = 15;
                bool eqRejected = false; try { loaded.Validate(); } catch (InvalidDataException) { eqRejected = true; }
                if (!eqRejected) throw new Exception("Out-of-range EQ accepted");

                // UI state-management & preferences tests
                string prefPath = Path.Combine(folder, "settings.json");
                AppPreferences customPrefs = new AppPreferences { Theme = ThemePreference.Dark, MinimizeToTrayOnClose = true, GlobalHotkeysEnabled = false, MiniPlayerAlwaysOnTop = true, MiniPlayerLeft = 120, MiniPlayerTop = 80 };
                PreferencesStore.Save(prefPath, customPrefs);
                AppPreferences prefs = PreferencesStore.Read(prefPath);
                if (prefs.Theme != ThemePreference.Dark || !prefs.MinimizeToTrayOnClose || prefs.GlobalHotkeysEnabled || !prefs.MiniPlayerAlwaysOnTop || prefs.MiniPlayerLeft != 120 || prefs.Hotkeys.Count != 7)
                    throw new Exception("Preferences roundtrip failed");
                File.Delete(prefPath);

                uint mod, vk; string norm;
                if (!GlobalHotkeyManager.TryParseGesture("Ctrl+Alt+R", out mod, out vk, out norm) || norm != "Ctrl+Alt+R")
                    throw new Exception("Hotkey parse failed");
                if (!GlobalHotkeyManager.TryParseGesture("ctrl+alt+up", out mod, out vk, out norm) || norm != "Ctrl+Alt+Up")
                    throw new Exception("Hotkey arrow parse failed");
                if (GlobalHotkeyManager.TryParseGesture("R", out mod, out vk, out norm))
                    throw new Exception("Hotkey without modifier accepted");
                using (var testSource = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("OmniAudioHotkeyTest") { Width = 1, Height = 1 }))
                using (GlobalHotkeyManager hkMgr = new GlobalHotkeyManager())
                {
                    hkMgr.Attach(testSource.Handle, delegate { });
                    List<string> dupConflicts = hkMgr.Apply(true, new List<HotkeySetting>
                    {
                        new HotkeySetting { Action = "ToggleRouting", Gesture = "InvalidKey" },
                        new HotkeySetting { Action = "ToggleMute", Gesture = "Ctrl+Alt+F9" },
                        new HotkeySetting { Action = "MasterUp", Gesture = "Ctrl+Alt+F9" }
                    });
                    if (dupConflicts.Count < 2) throw new Exception("Invalid/duplicate hotkey gestures not reported");
                }

                MainViewModel vm = new MainViewModel();
                EndpointSnapshot snap = new EndpointSnapshot(1, DateTime.UtcNow, false,
                    new[] {
                        new EndpointInfo("src-id", "Source Device", 1, "Desc", "Adapter", "Audio", 3),
                        new EndpointInfo("out-id", "Output Device", 1, "Desc", "Adapter", "Audio", 1)
                    },
                    new[] { "src-id", "src-id", "src-id" }, new string[0]);
                vm.ApplySnapshot(snap);
                if (vm.ForwardableOutputs.Count != 1 || vm.ForwardableOutputs[0].Id != "out-id") throw new Exception("Direct source not excluded from forwardable outputs");
                if (vm.AllDevices.Count != 2 || !vm.AllDevices[1].IsSource) throw new Exception("Direct source flag mismatch");
                vm.ForwardableOutputs[0].Volume = 150;
                if (vm.ForwardableOutputs[0].Volume != 100) throw new Exception("Output volume clamping failed");
                vm.ForwardableOutputs[0].Delay = 3000;
                if (vm.ForwardableOutputs[0].Delay != 2000) throw new Exception("Output delay clamping failed");
                vm.MasterMuted = true;
                if (vm.MasterVolume != 0) throw new Exception("Master mute failed");
                Profile mutedProfile = new Profile { Name = "MasterMuted", Source = "src-id", Master = vm.MasterVolume, Outputs = new List<SavedOutput> { new SavedOutput { Id = "out-id", Selected = true, Volume = 80 } } };
                if (WorkerHost.Configuration(mutedProfile).Outputs.Length != 1 || mutedProfile.Master != 0) throw new Exception("Master mute profile mismatch");
                vm.MasterMuted = false;
                if (vm.MasterVolume != 50) throw new Exception("Master unmute restore failed");
                vm.ForwardableOutputs[0].Selected = true;
                if (!vm.HasSelectedOutputs || vm.BuildProfile(true).Outputs.Count != 1) throw new Exception("Enable forwarded output failed");
                vm.ForwardableOutputs[0].Selected = false;
                if (vm.HasSelectedOutputs) throw new Exception("Disable forwarded output failed");
                Profile missingOutProfile = new Profile { Name = "Missing", Master = 60, Outputs = new List<SavedOutput> { new SavedOutput { Id = "offline-id", Selected = true } } };
                vm.RefreshProfileDisplay(new List<Profile> { missingOutProfile }, snap);
                if (!vm.SavedProfiles[0].HasUnavailable) throw new Exception("Unavailable saved device not flagged");

                // Mini-player state sync, position clamping, and repeated control stress
                double savedLeft = 0, savedTop = 0; bool savedPin = false;
                for (int i = 0; i < 10; i++)
                {
                    MiniPlayerWindow mp = new MiniPlayerWindow(vm, i % 2 == 0 ? ThemePreference.Dark : ThemePreference.Light, i % 2 == 0, -5000, 99999,
                        delegate { }, delegate { }, delegate { },
                        delegate(double l, double t, bool p) { savedLeft = l; savedTop = t; savedPin = p; });
                    if (mp.Left < SystemParameters.VirtualScreenLeft || mp.Top > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight)
                        throw new Exception("Mini-player position clamping failed");
                    vm.MasterVolume = 20 + i;
                    vm.MasterMuted = i % 2 == 1;
                    vm.StatusLevel = i % 2 == 0 ? "Good" : "Idle";
                    vm.ForwardableOutputs[0].Volume = 30 + i;
                    vm.ForwardableOutputs[0].Delay = i * 50;
                    vm.ForwardableOutputs[0].EqLow = (i % 5) - 2;
                    mp.SetAlwaysOnTop(true);
                    if (!mp.Topmost) throw new Exception("Mini-player SetAlwaysOnTop(true) failed");
                    mp.SetAlwaysOnTop(false);
                    if (mp.Topmost) throw new Exception("Mini-player SetAlwaysOnTop(false) failed");
                    mp.ApplyTheme(ThemePreference.Light);
                    if (((System.Windows.Media.SolidColorBrush)mp.Resources["BgCanvas"]).Color.ToString() != "#FFF4F5F7")
                        throw new Exception("Mini-player light theme failed");
                    mp.ApplyTheme(ThemePreference.Dark);
                    if (((System.Windows.Media.SolidColorBrush)mp.Resources["BgCanvas"]).Color.ToString() != "#FF141619")
                        throw new Exception("Mini-player dark theme failed");
                    mp.Close();
                }
                if (savedLeft < SystemParameters.VirtualScreenLeft) throw new Exception("Mini-player saved position not clamped");

                // UpdateChecker SemVer, pre-release filtering, missing-asset, and SHA-256 parsing checks
                if (!SemVer.TryParse("v0.5.0", out SemVer sv5) || !SemVer.TryParse("0.5.0-beta.1", out SemVer svPre) || sv5.CompareTo(svPre) <= 0)
                    throw new Exception("SemVer precedence failed");
                if (SemVer.TryParse("latest", out _) || SemVer.TryParse("1.2", out _) || SemVer.TryParse("1.2.x", out _))
                    throw new Exception("Malformed SemVer accepted");
                string mockReleases = "[{\"tag_name\":\"v0.6.0-rc.1\",\"prerelease\":true,\"draft\":false,\"html_url\":\"https://github.com/afrid995/OmniAudio/releases/tag/v0.6.0-rc.1\",\"body\":\"RC\",\"assets\":[]},"
                    + "{\"tag_name\":\"v0.5.1\",\"prerelease\":false,\"draft\":false,\"html_url\":\"https://github.com/afrid995/OmniAudio/releases/tag/v0.5.1\",\"body\":\"Stable\",\"assets\":[{\"name\":\"OmniAudio-Setup-0.5.1.exe\",\"browser_download_url\":\"https://github.com/afrid995/OmniAudio/releases/download/v0.5.1/OmniAudio-Setup-0.5.1.exe\"}]}]";
                UpdateCheckResult stableRes = UpdateChecker.ParseReleasesJson(mockReleases, "0.5.0", false);
                if (!stableRes.Succeeded || !stableRes.UpdateAvailable || stableRes.LatestVersion != "0.5.1" || stableRes.ChecksumsUrl != null)
                    throw new Exception("Stable release filter or missing checksum handling failed");
                UpdateCheckResult preRes = UpdateChecker.ParseReleasesJson(mockReleases, "0.5.0", true);
                if (!preRes.Succeeded || preRes.LatestVersion != "0.6.0-rc.1")
                    throw new Exception("Prerelease filter failed");
                if (UpdateChecker.ParseReleasesJson("{bad", "0.5.0", false).Succeeded)
                    throw new Exception("Malformed release JSON accepted");
                if (UpdateChecker.IsAllowedDownloadUrl("http://github.com/afrid995/OmniAudio/b.exe") || UpdateChecker.IsAllowedDownloadUrl("https://github.com/other/OmniAudio/b.exe") || !UpdateChecker.IsAllowedDownloadUrl("https://github.com/afrid995/OmniAudio/releases/download/v0.5.1/x.exe"))
                    throw new Exception("Update URL ownership validation failed");
                string mockSums = "Algorithm : SHA256\r\nHash      : ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789\r\nPath      : D:\\OmniAudio\\dist\\OmniAudio-Setup-0.5.1.exe\r\n";
                if (UpdateChecker.ParseSha256Sums(mockSums, "OmniAudio-Setup-0.5.1.exe") != "ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789")
                    throw new Exception("SHA256SUMS Format-List parsing failed");
                string stdSums = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef  OmniAudio-Setup-0.5.1.exe\n";
                if (UpdateChecker.ParseSha256Sums(stdSums, "OmniAudio-Setup-0.5.1.exe") != "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF")
                    throw new Exception("SHA256SUMS standard format parsing failed");

                File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "desktop-tests.txt"), "PASS: core regressions; profile roundtrip; preferences roundtrip; hotkey validation; mini-player sync/clamping; update-checker SemVer/filtering/SHA256; UI ViewModel checks. UTC=" + DateTime.UtcNow.ToString("O"));
                return code;
            }
            finally { File.Delete(path); Directory.Delete(folder); }
        }
    }
}
