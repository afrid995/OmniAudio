using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace OmniAudio
{
    internal sealed class WorkerRequest
    {
        public Profile Profile { get; set; }
        public bool Paused { get; set; }
        public bool Stop { get; set; }
        public int ProcessId { get; set; }
    }
    internal sealed class WorkerOutput
    {
        public string Id { get; set; }
        public string State { get; set; }
        public string Error { get; set; }
        public string Format { get; set; }
        public int Queued { get; set; }
        public long Frames { get; set; }
        public long Dropped { get; set; }
        public long Starved { get; set; }
        public long Restarts { get; set; }
        public double ClockPpm { get; set; }
        public double CorrectionPpm { get; set; }
    }
    internal sealed class WorkerStatus
    {
        public string State { get; set; }
        public string Error { get; set; }
        public string Source { get; set; }
        public long Captured { get; set; }
        public long Nonzero { get; set; }
        public float Peak { get; set; }
        public long Discontinuities { get; set; }
        public List<WorkerOutput> Outputs { get; set; } = new List<WorkerOutput>();
        internal static WorkerStatus From(LiveRouter router)
        {
            WorkerStatus result = new WorkerStatus { State = router.Status, Error = router.Error, Source = router.ResolvedSource,
                Captured = router.CapturedFrames, Nonzero = router.NonzeroSamples, Peak = router.CapturePeak, Discontinuities = router.Discontinuities };
            foreach (LiveOutput output in router.Outputs)
            {
                LiveProcessor dsp = output.Processor;
                result.Outputs.Add(new WorkerOutput { Id = output.Options.Id, State = output.Status, Error = output.Error, Format = output.Format,
                    Queued = output.Queue.Count, Frames = output.SubmittedFrames, Dropped = output.Queue.Dropped, Restarts = output.Restarts,
                    Starved = dsp == null ? 0 : dsp.StarvedFrames, ClockPpm = output.ClockPpm, CorrectionPpm = dsp == null ? 0 : dsp.CorrectionPpm });
            }
            return result;
        }
    }
    internal static class WorkerHost
    {
        internal static RoutingConfiguration Configuration(Profile profile)
        {
            profile.Validate(); List<OutputOptions> outputs = new List<OutputOptions>();
            foreach (SavedOutput output in profile.Outputs)
                if (output.Selected) outputs.Add(new OutputOptions(output.Id, output.Volume / 100f, output.Muted, output.Delay, output.EqLow, output.EqMid, output.EqHigh));
            return new RoutingConfiguration(profile.Source, outputs.ToArray(), profile.ProcessId);
        }
        private const string EngineMutexName = "Local\\OmniAudio-Desktop-Engine";
        internal static async Task<int> Run(string pipeName)
        {
            bool ownsEngine;
            using (Mutex engineLock = new Mutex(false, EngineMutexName))
            {
                try { ownsEngine = engineLock.WaitOne(3000); }
                catch (AbandonedMutexException) { ownsEngine = true; }
                if (!ownsEngine) throw new InvalidOperationException("Another OmniAudio audio engine is already active");
                try
                {
                    using (NamedPipeClientStream pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly))
                    {
                        await pipe.ConnectAsync(5000);
                        using (StreamReader reader = new StreamReader(pipe, leaveOpen: true))
                        using (StreamWriter writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true })
                        using (EndpointManager manager = new EndpointManager())
                        {
                            manager.WaitForInitial(5000);
                            LiveRouter router = null; string previousProfile = null;
                            try
                            {
                                while (true)
                                {
                                    // Parent gone/hung: terminate this private worker after a bounded IPC wait.
                                    string line = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(15));
                                    if (line == null) break;
                                    if (line.Length > 131072) throw new InvalidDataException("IPC request too large");
                                    WorkerRequest request = JsonSerializer.Deserialize<WorkerRequest>(line);
                                    if (request == null) throw new InvalidDataException("Empty worker request");
                                    if (request.Stop)
                                    {
                                        if (router != null) { router.Dispose(); router = null; }
                                        await writer.WriteLineAsync(JsonSerializer.Serialize(new WorkerStatus { State = "Stopped" })); break;
                                    }
                                    request.Profile.ProcessId = request.ProcessId;
                                    string serialized = JsonSerializer.Serialize(request.Profile) + ":pid=" + request.ProcessId;
                                    RoutingConfiguration config = Configuration(request.Profile);
                                    if (router == null) router = new LiveRouter(manager, config);
                                    else if (serialized != previousProfile) router.Configure(config);
                                    previousProfile = serialized;
                                    router.MasterGain = request.Profile.Master / 100f;
                                    router.Adaptive = request.Profile.Adaptive; router.Paused = request.Paused;
                                    await writer.WriteLineAsync(JsonSerializer.Serialize(WorkerStatus.From(router)));
                                }
                            }
                            finally { if (router != null) router.Dispose(); }
                        }
                    }
                }
                finally { try { engineLock.ReleaseMutex(); } catch (ApplicationException) { } }
            }
            return 0;
        }
    }

    internal sealed class WorkerBridge : IDisposable
    {
        private readonly NamedPipeServerStream pipe;
        private readonly Process process;
        private StreamReader reader;
        private StreamWriter writer;
        internal static void CleanupOrphanWorkers()
        {
            // Called only after acquiring the single-instance UI mutex, so any lingering
            // same-session OmniAudio.Desktop process without a visible window is an orphan.
            int currentSession = Process.GetCurrentProcess().SessionId;
            foreach (Process candidate in Process.GetProcessesByName("OmniAudio.Desktop"))
            {
                using (candidate)
                {
                    if (candidate.Id == Environment.ProcessId) continue;
                    try
                    {
                        if (candidate.SessionId != currentSession) continue;
                        string exe = candidate.MainModule?.FileName;
                        if (exe != null && exe.EndsWith("OmniAudio.Desktop.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            if (candidate.MainWindowHandle == IntPtr.Zero)
                            {
                                candidate.Kill(true);
                                candidate.WaitForExit(1000);
                            }
                        }
                    }
                    catch { }
                }
            }
        }
        internal WorkerBridge()
        {
            string pipeName = "OmniAudio-" + Guid.NewGuid().ToString("N");
            pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            ProcessStartInfo start = new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false, CreateNoWindow = true };
            // Supports both apphost launches and `dotnet OmniAudio.Desktop.dll`.
            if (Path.GetFileNameWithoutExtension(Environment.ProcessPath).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                start.ArgumentList.Add(typeof(WorkerBridge).Assembly.Location);
            start.ArgumentList.Add("--engine"); start.ArgumentList.Add(pipeName);
            try { process = Process.Start(start); }
            catch { pipe.Dispose(); throw; }
        }
        internal async Task Connect()
        {
            using (CancellationTokenSource timeout = new CancellationTokenSource(8000)) await pipe.WaitForConnectionAsync(timeout.Token);
            reader = new StreamReader(pipe, leaveOpen: true);
            writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
        }
        internal async Task<WorkerStatus> Exchange(WorkerRequest request)
        {
            await writer.WriteLineAsync(JsonSerializer.Serialize(request)).WaitAsync(TimeSpan.FromSeconds(3));
            string response = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(request.Stop ? 8 : 3));
            if (response == null || response.Length > 131072) throw new IOException("Audio worker disconnected");
            return JsonSerializer.Deserialize<WorkerStatus>(response) ?? throw new IOException("Invalid worker status");
        }
        public void Dispose()
        {
            writer?.Dispose(); reader?.Dispose(); pipe.Dispose();
            if (!process.HasExited && !process.WaitForExit(1000)) process.Kill(true);
            process.Dispose();
        }
    }
}
