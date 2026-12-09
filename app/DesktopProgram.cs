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
                PreferencesStore.Save(prefPath, new AppPreferences { Theme = ThemePreference.Dark, MinimizeToTrayOnClose = true });
                AppPreferences prefs = PreferencesStore.Read(prefPath);
                if (prefs.Theme != ThemePreference.Dark || !prefs.MinimizeToTrayOnClose) throw new Exception("Preferences roundtrip failed");
                File.Delete(prefPath);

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

                File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "desktop-tests.txt"), "PASS: core regressions; profile roundtrip; preferences roundtrip; UI ViewModel state/clamping/direct-source/unavailable-profile checks. UTC=" + DateTime.UtcNow.ToString("O"));
                return code;
            }
            finally { File.Delete(path); Directory.Delete(folder); }
        }
    }
}
