using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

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
                bool smoke = args.Length == 1 && args[0] == "--smoke-test";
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
                    Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
                    Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                    Application.Run(new MainWindow(smoke));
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
                MessageBox.Show(ex.Message, "OmniAudio could not start", MessageBoxButtons.OK, MessageBoxIcon.Error); return 1;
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
                File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "desktop-tests.txt"), "PASS: core regressions; profile roundtrip; invalid profile rejection; worker configuration. UTC=" + DateTime.UtcNow.ToString("O"));
                return code;
            }
            finally { File.Delete(path); Directory.Delete(folder); }
        }
    }
}
