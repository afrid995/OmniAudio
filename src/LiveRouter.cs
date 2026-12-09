using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace OmniAudio
{
    internal sealed class RoutingConfiguration
    {
        internal readonly string SourceId; // null follows the multimedia default.
        internal readonly OutputOptions[] Outputs;
        internal readonly int ProcessId;
        internal RoutingConfiguration(string sourceId, OutputOptions[] outputs) : this(sourceId, outputs, 0) { }
        internal RoutingConfiguration(string sourceId, OutputOptions[] outputs, int processId)
        {
            if (processId < 0) throw new ArgumentOutOfRangeException("processId");
            if (outputs == null || outputs.Length < 1 || outputs.Length > 8) throw new ArgumentException("Select one to eight forwarded outputs");
            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (OutputOptions output in outputs)
                if (output == null || !ids.Add(output.Id) || String.Equals(output.Id, sourceId, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Outputs must be unique and exclude the capture source");
            SourceId = sourceId; Outputs = (OutputOptions[])outputs.Clone(); ProcessId = processId;
        }
    }

    internal sealed class LiveOutput
    {
        internal readonly StereoQueue Queue = new StereoQueue(48000 * 3);
        private readonly LiveRouter router;
        private readonly ManualResetEvent cancel = new ManualResetEvent(false);
        private readonly Thread worker;
        private OutputOptions options;
        private LiveProcessor processor;
        private int handleReleased;
        internal string Status = "Waiting", Error, Format;
        internal long SubmittedFrames, Restarts;
        internal double ClockPpm;
        internal OutputOptions Options { get { return Volatile.Read(ref options); } }
        internal LiveProcessor Processor { get { return Volatile.Read(ref processor); } }
        internal bool Alive { get { return worker.IsAlive; } }
        internal LiveOutput(LiveRouter router, OutputOptions options)
        {
            this.router = router; this.options = options;
            worker = new Thread(Run) { IsBackground = true, Name = "OmniAudio render" };
            worker.SetApartmentState(ApartmentState.MTA); worker.Start();
        }
        internal void Update(OutputOptions value) { Volatile.Write(ref options, value); }
        internal void RequestStop() { try { cancel.Set(); } catch (ObjectDisposedException) { } }
        internal bool Join(int milliseconds) { return worker.Join(milliseconds); }
        private void Run()
        {
            try
            {
                while (!cancel.WaitOne(0))
                {
                    try
                    {
                        using (LiveAudioSession session = new LiveAudioSession(Options.Id, false))
                        {
                            Format = session.NativeFormat;
                            float[] samples = new float[checked((int)session.Capacity * 2)];
                            LiveProcessor processing = new LiveProcessor(Queue); Volatile.Write(ref processor, processing);
                            Queue.Consume(Queue.Count);
                            IntPtr prefill; Native.Check(session.Render.GetBuffer(session.Capacity, out prefill), "Prefill live output");
                            Native.Check(session.Render.ReleaseBuffer(session.Capacity, 2), "Release silent prefill");
                            session.Start(); Status = "Rendering"; Error = null;
                            WaitHandle[] waits = new WaitHandle[] { cancel, session.Ready };
                            Stopwatch pulse = Stopwatch.StartNew();
                            ulong previousPosition = 0, previousQpc = 0;
                            while (!cancel.WaitOne(0))
                            {
                                int wake = WaitHandle.WaitAny(waits, 1000);
                                if (wake == 0) break;
                                if (wake == WaitHandle.WaitTimeout) throw new TimeoutException("Output stopped signaling audio events");
                                uint padding; Native.Check(session.Client.GetCurrentPadding(out padding), "Live output padding");
                                if (padding > session.Capacity) throw new InvalidOperationException("Padding exceeds capacity");
                                int count = (int)(session.Capacity - padding);
                                if (count == 0) continue;
                                processing.Fill(samples, count, Options, router.MasterGain, router.Paused, router.Adaptive);
                                IntPtr data; Native.Check(session.Render.GetBuffer((uint)count, out data), "Acquire live render buffer");
                                bool copied = false;
                                try { Marshal.Copy(samples, 0, data, count * 2); copied = true; }
                                finally { Native.Check(session.Render.ReleaseBuffer((uint)count, copied ? 0U : 2U), "Release live render buffer"); }
                                Interlocked.Add(ref SubmittedFrames, count);
                                if (pulse.ElapsedMilliseconds >= 1000)
                                {
                                    ulong position, qpc; int hr = session.Clock.GetPosition(out position, out qpc);
                                    Native.Check(hr, "Read output clock");
                                    if (hr == 0 && previousQpc != 0 && qpc > previousQpc && position >= previousPosition && session.ClockFrequency != 0)
                                        ClockPpm = ((position - previousPosition) / (double)session.ClockFrequency / ((qpc - previousQpc) / 10000000.0) - 1) * 1000000;
                                    if (hr == 0) { previousPosition = position; previousQpc = qpc; }
                                    pulse.Restart();
                                }
                            }
                        }
                    }
                    catch (Exception ex) { Error = ex.Message; Status = "Recovering"; Interlocked.Increment(ref Restarts); }
                    if (!cancel.WaitOne(1000)) continue;
                }
            }
            finally { Status = "Stopped"; /* cancel remains valid for late control requests */ }
        }
        internal void ReleaseHandle() { if (!worker.IsAlive && Interlocked.Exchange(ref handleReleased, 1) == 0) cancel.Dispose(); }
    }

    internal sealed class LiveRouter : IDisposable
    {
        private readonly EndpointManager endpoints;
        private readonly ManualResetEvent cancel = new ManualResetEvent(false);
        private readonly Thread worker;
        private RoutingConfiguration configuration;
        private LiveOutput[] outputs = new LiveOutput[0];
        private int paused, adaptive = 1;
        private float masterGain = 0.5f;
        internal string Status = "Starting", Error, ResolvedSource, SourceFormat;
        internal long CapturedFrames, Discontinuities, SilentFrames, NonzeroSamples;
        internal float CapturePeak;
        internal bool Stopped { get { return !worker.IsAlive; } }
        internal bool Paused { get { return Volatile.Read(ref paused) != 0; } set { Volatile.Write(ref paused, value ? 1 : 0); } }
        internal bool Adaptive { get { return Volatile.Read(ref adaptive) != 0; } set { Volatile.Write(ref adaptive, value ? 1 : 0); } }
        internal float MasterGain
        {
            get { return Volatile.Read(ref masterGain); }
            set { if (Single.IsNaN(value) || value < 0 || value > 1) throw new ArgumentOutOfRangeException("value"); Volatile.Write(ref masterGain, value); }
        }
        internal LiveOutput[] Outputs { get { return Volatile.Read(ref outputs); } }
        internal LiveRouter(EndpointManager endpoints, RoutingConfiguration configuration)
        {
            this.endpoints = endpoints; this.configuration = configuration;
            worker = new Thread(Run) { IsBackground = true, Name = "OmniAudio capture" };
            worker.SetApartmentState(ApartmentState.MTA); worker.Start();
        }
        internal void Configure(RoutingConfiguration value) { Volatile.Write(ref configuration, value); }
        private string Source(RoutingConfiguration config) { return config.SourceId ?? endpoints.Snapshot.DefaultIds[1]; }
        private void Reconcile(RoutingConfiguration config, string source)
        {
            List<LiveOutput> next = new List<LiveOutput>();
            LiveOutput[] previous = Outputs;
            foreach (OutputOptions option in config.Outputs)
            {
                if (String.Equals(option.Id, source, StringComparison.OrdinalIgnoreCase)) continue;
                LiveOutput existing = Array.Find(previous, delegate(LiveOutput item) { return item.Options.Id == option.Id; });
                if (existing == null) existing = new LiveOutput(this, option); else existing.Update(option);
                next.Add(existing);
            }
            // Keep ALL owners reachable until removal has completed, including a hung
            // removed renderer. Never lose the reference and launch a duplicate owner.
            List<LiveOutput> owned = new List<LiveOutput>(next);
            foreach (LiveOutput item in previous) if (!owned.Contains(item)) owned.Add(item);
            Volatile.Write(ref outputs, owned.ToArray());
            foreach (LiveOutput item in previous)
                if (!next.Contains(item)) { item.RequestStop(); if (!item.Join(3000)) throw new TimeoutException("Removed output stuck in driver; stop routing before retrying"); item.ReleaseHandle(); }
            Volatile.Write(ref outputs, next.ToArray());
        }
        private void StopOutputs()
        {
            LiveOutput[] current = Outputs;
            foreach (LiveOutput output in current) output.RequestStop();
            bool complete = true;
            foreach (LiveOutput output in current) { if (!output.Join(3000)) complete = false; else output.ReleaseHandle(); }
            if (!complete) throw new TimeoutException("Render driver did not stop; restart application before routing again");
            Volatile.Write(ref outputs, new LiveOutput[0]);
        }
        private void Run()
        {
            Process targetProcess = null;
            int targetId = 0;
            try
            {
                while (!cancel.WaitOne(0))
                {
                    try
                    {
                        RoutingConfiguration config = Volatile.Read(ref configuration);
                        if (config.ProcessId != targetId)
                        {
                            if (targetProcess != null) targetProcess.Dispose();
                            targetProcess = config.ProcessId == 0 ? null : Process.GetProcessById(config.ProcessId);
                            targetId = config.ProcessId;
                        }
                        if (targetProcess != null && targetProcess.HasExited) { Error = "Selected process exited; choose a new process explicitly"; cancel.Set(); break; }
                        string source = Source(config);
                        if (String.IsNullOrEmpty(source)) throw new InvalidOperationException("No active default source");
                        ResolvedSource = source;
                        Reconcile(config, source);
                        if (Outputs.Length == 0) throw new InvalidOperationException("No forwarded output remaining after excluding capture source");
                        using (LiveAudioSession session = new LiveAudioSession(source, true, config.ProcessId))
                        {
                            SourceFormat = session.NativeFormat;
                            float[] samples = new float[checked((int)session.Capacity * 2)];
                            session.Start(); Status = "Capturing"; Error = null;
                            WaitHandle[] waits = new WaitHandle[] { cancel, session.Ready };
                            while (!cancel.WaitOne(0))
                            {
                                if (WaitHandle.WaitAny(waits, 100) == 0) break;
                                if (targetProcess != null && targetProcess.HasExited) { Error = "Selected process exited"; cancel.Set(); break; }
                                RoutingConfiguration latest = Volatile.Read(ref configuration);
                                if (!String.Equals(Source(latest), source, StringComparison.OrdinalIgnoreCase) || latest.ProcessId != config.ProcessId) break;
                                if (!Object.ReferenceEquals(latest, config)) { Reconcile(latest, source); config = latest; }
                                uint packet; Native.Check(session.Capture.GetNextPacketSize(out packet), "Read capture packet size");
                                // Bound batch work so a busy producer cannot starve cancellation/configuration.
                                int batch = 0;
                                while (packet != 0 && batch++ < 128 && !cancel.WaitOne(0))
                                {
                                    IntPtr data; uint count, flags; ulong devicePosition, qpc;
                                    Native.Check(session.Capture.GetBuffer(out data, out count, out flags, out devicePosition, out qpc), "Acquire loopback buffer");
                                    try
                                    {
                                        if (count > session.Capacity) throw new InvalidOperationException("Capture packet exceeds allocated buffer");
                                        if ((flags & 1) != 0) Interlocked.Increment(ref Discontinuities);
                                        if ((flags & 2) != 0) { Array.Clear(samples, 0, (int)count * 2); Interlocked.Add(ref SilentFrames, count); }
                                        else Marshal.Copy(data, samples, 0, checked((int)count * 2));
                                        float peak = 0; long nonzero = 0;
                                        for (int i = 0; i < count * 2; i++)
                                        {
                                            if (Single.IsNaN(samples[i]) || Single.IsInfinity(samples[i])) samples[i] = 0;
                                            peak = Math.Max(peak, Math.Abs(samples[i])); if (samples[i] != 0) nonzero++;
                                        }
                                        CapturePeak = peak; Interlocked.Add(ref NonzeroSamples, nonzero);
                                        Interlocked.Add(ref CapturedFrames, count);
                                        if (!Paused) foreach (LiveOutput output in Outputs) output.Queue.Write(samples, (int)count);
                                    }
                                    finally { Native.Check(session.Capture.ReleaseBuffer(count), "Release loopback buffer"); }
                                    Native.Check(session.Capture.GetNextPacketSize(out packet), "Read next capture packet");
                                }
                            }
                        }
                    }
                    catch (Exception ex) { Error = ex.Message; Status = "Recovering source"; }
                    StopOutputs(); // Stop old renderers before resolving a different source: no feedback window.
                    if (cancel.WaitOne(1000)) break;
                }
                Status = "Stopped";
            }
            catch (Exception ex) { Error = ex.Message; Status = "Cleanup blocked"; }
            finally
            {
                if (targetProcess != null) targetProcess.Dispose();
                // Keep cancellation event valid until Dispose has joined this worker.
                foreach (LiveOutput output in Outputs) output.RequestStop();
            }
        }
        internal void RequestStop() { cancel.Set(); }
        public void Dispose()
        {
            RequestStop();
            if (!worker.Join(12000)) throw new TimeoutException("Capture driver blocked; graceful cleanup unconfirmed");
            if (Outputs.Length != 0) throw new TimeoutException("Output cleanup incomplete; restart application");
            cancel.Dispose();
        }
    }
}
