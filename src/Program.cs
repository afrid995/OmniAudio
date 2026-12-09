using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace OmniAudio
{
    internal sealed class Endpoint
    {
        internal string Id, Name;
        internal uint State;
        internal static string StateName(uint state)
        {
            switch (state) { case 1: return "ACTIVE"; case 2: return "DISABLED"; case 4: return "NOT_PRESENT"; case 8: return "UNPLUGGED"; default: return "STATE_" + state; }
        }
    }
    internal static class Devices
    {
        internal static void InspectActiveVolumes(IList<Endpoint> endpoints)
        {
            IMMDeviceEnumerator enumerator = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new DeviceEnumerator();
                foreach (Endpoint endpoint in endpoints)
                {
                    if (endpoint.State != 1) continue;
                    IMMDevice device = null;
                    IAudioEndpointVolume volume = null;
                    try
                    {
                        Native.Check(enumerator.GetDevice(endpoint.Id, out device), "GetDevice");
                        Guid iid = typeof(IAudioEndpointVolume).GUID;
                        object value;
                        Native.Check(device.Activate(ref iid, 23, IntPtr.Zero, out value), "Activate endpoint volume");
                        volume = (IAudioEndpointVolume)value;
                        float level;
                        bool muted;
                        Native.Check(volume.GetMasterVolumeLevelScalar(out level), "GetMasterVolumeLevelScalar");
                        Native.Check(volume.GetMute(out muted), "GetMute");
                        Console.WriteLine("READ-ONLY VOLUME {0}: scalar={1:F3}, muted={2} (does not reveal receiver volume)", endpoint.Name, level, muted);
                    }
                    catch (Exception ex) { Console.WriteLine("VOLUME INSPECTION ERROR " + endpoint.Name + ": " + ex.Message); }
                    finally { Native.Release(volume); Native.Release(device); }
                }
            }
            finally { Native.Release(enumerator); }
        }
        internal static List<Endpoint> Enumerate()
        {
            using (WindowsEndpointSource source = new WindowsEndpointSource())
            {
                source.Start(null);
                EndpointSnapshot snapshot = source.Read();
                foreach (string error in snapshot.Errors) Console.Error.WriteLine("ENDPOINT WARNING: " + error);
                if (snapshot.IsStale) throw new InvalidOperationException("Endpoint enumeration was incomplete; retry after device changes settle");
                List<Endpoint> devices = new List<Endpoint>();
                foreach (EndpointInfo info in snapshot.Endpoints)
                    devices.Add(new Endpoint { Id = info.Id, Name = info.Name, State = info.State });
                return devices;
            }
        }
    }

    internal sealed class Playback
    {
        internal Endpoint Endpoint;
        internal int Seconds;
        internal CountdownEvent Ready;
        internal ManualResetEvent StartGate, Cancel;
        internal bool Succeeded;
        internal readonly List<string> Log = new List<string>();

        private static void Submit(IAudioRenderClient render, byte[] signal, int block, uint frames, ref int sent)
        {
            if (frames == 0) return;
            IntPtr data;
            Native.Check(render.GetBuffer(frames, out data), "GetBuffer");
            // Always release a successfully acquired buffer, even on a managed copy failure.
            bool copied = false;
            try { Marshal.Copy(signal, checked(sent * block), data, checked((int)frames * block)); copied = true; }
            finally { Native.Check(render.ReleaseBuffer(frames, copied ? 0U : 2U), "ReleaseBuffer"); }
            sent += (int)frames;
        }
        internal void Run()
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            IAudioClient client = null;
            IAudioRenderClient render = null;
            IAudioClock clock = null;
            IntPtr mix = IntPtr.Zero;
            bool ready = false, started = false;
            EventWaitHandle audioEvent = new EventWaitHandle(false, EventResetMode.AutoReset);
            try
            {
                enumerator = (IMMDeviceEnumerator)new DeviceEnumerator();
                Native.Check(enumerator.GetDevice(Endpoint.Id, out device), "GetDevice");
                uint state;
                Native.Check(device.GetState(out state), "GetState");
                if (state != 1) throw new InvalidOperationException("Endpoint is no longer active");
                Guid iid = typeof(IAudioClient).GUID;
                object value;
                Native.Check(device.Activate(ref iid, 23, IntPtr.Zero, out value), "Activate IAudioClient");
                client = (IAudioClient)value;
                Native.Check(client.GetMixFormat(out mix), "GetMixFormat");
                AudioFormat format = AudioFormat.Read(mix);
                byte[] signal = Signal.Create(format, Seconds);
                // Shared mode, event callbacks, 100 ms requested buffer, engine-selected period.
                Native.Check(client.Initialize(0, 0x00040000, 1000000, 0, mix, IntPtr.Zero), "Initialize(shared,event)");
                Native.Check(client.SetEventHandle(audioEvent.SafeWaitHandle.DangerousGetHandle()), "SetEventHandle");
                uint capacity;
                Native.Check(client.GetBufferSize(out capacity), "GetBufferSize");
                if (capacity == 0) throw new InvalidOperationException("Empty endpoint buffer");
                long latency;
                Native.Check(client.GetStreamLatency(out latency), "GetStreamLatency");
                iid = typeof(IAudioRenderClient).GUID;
                Native.Check(client.GetService(ref iid, out value), "GetService IAudioRenderClient");
                render = (IAudioRenderClient)value;
                iid = typeof(ISimpleAudioVolume).GUID;
                int sessionHr = client.GetService(ref iid, out value);
                if (sessionHr >= 0)
                {
                    ISimpleAudioVolume sessionVolume = (ISimpleAudioVolume)value;
                    try
                    {
                        float level; bool muted;
                        int levelHr = sessionVolume.GetMasterVolume(out level);
                        int muteHr = sessionVolume.GetMute(out muted);
                        Log.Add("SESSION read-only scalar=" + level + "; muted=" + muted + "; volume HRESULT=0x" + levelHr.ToString("X8") + "; mute HRESULT=0x" + muteHr.ToString("X8"));
                    }
                    finally { Native.Release(sessionVolume); }
                }
                else Log.Add("SESSION inspection unavailable HRESULT=0x" + sessionHr.ToString("X8"));
                iid = typeof(IAudioClock).GUID;
                int clockHr = client.GetService(ref iid, out value);
                if (clockHr >= 0) clock = (IAudioClock)value;
                ulong clockFrequency = 0;
                if (clock != null) clockHr = clock.GetFrequency(out clockFrequency);
                Log.Add("CLOCK frequency=" + clockFrequency + "; HRESULT=0x" + clockHr.ToString("X8"));
                Log.Add("INITIALIZED " + format + "; buffer=" + capacity + " frames; API latency=" + (latency / 10000.0) + " ms (not acoustic latency)");
                Log.Add("BUFFER duration=" + (capacity * 1000.0 / format.Rate) + " ms; nominal signal=" + (Seconds * 1000) + " ms; latency raw=" + latency + " x100ns; QPC frequency=" + Stopwatch.Frequency);
                int sent = 0, total = signal.Length / format.Block;
                Submit(render, signal, format.Block, Math.Min(capacity, (uint)total), ref sent);
                uint prefillPadding;
                Native.Check(client.GetCurrentPadding(out prefillPadding), "Padding after prefill");
                long prefillTick = Stopwatch.GetTimestamp();
                int prefilled = sent;
                WaitHandle[] startWait = { Cancel, StartGate };
                WaitHandle[] renderWait = { Cancel, audioEvent };
                Stopwatch elapsed = new Stopwatch();
                PlaybackTelemetry telemetry = new PlaybackTelemetry();
                Ready.Signal(); ready = true;
                if (WaitHandle.WaitAny(startWait) == 0) { Log.Add("CANCELLED before start"); return; }
                uint beforeStartPadding;
                Native.Check(client.GetCurrentPadding(out beforeStartPadding), "Padding before Start");
                long startTick = Stopwatch.GetTimestamp();
                Native.Check(client.Start(), "Start");
                long startReturnTick = Stopwatch.GetTimestamp();
                started = true;
                elapsed.Start();
                ulong initialPosition = 0, initialQpc = 0;
                int initialClockHr = clock == null ? unchecked((int)0x80004002) : clock.GetPosition(out initialPosition, out initialQpc);
                int wakeups = 0;
                long lastSubmitTick = startTick;
                while (true)
                {
                    if (Cancel.WaitOne(0)) { Log.Add("CANCELLED"); return; }
                    uint padding;
                    Native.Check(client.GetCurrentPadding(out padding), "GetCurrentPadding");
                    if (padding > capacity) throw new InvalidOperationException("Padding exceeds capacity");
                    telemetry.Observe(padding, sent < total, Stopwatch.GetTimestamp());
                    if (sent == total && padding == 0) break;
                    uint available = Math.Min(capacity - padding, (uint)(total - sent));
                    Submit(render, signal, format.Block, available, ref sent);
                    if (available != 0) lastSubmitTick = Stopwatch.GetTimestamp();
                    if (elapsed.ElapsedMilliseconds > (Seconds + 5) * 1000)
                        throw new TimeoutException("Stream did not drain within bounded playback deadline");
                    int wait = WaitHandle.WaitAny(renderWait, 1000);
                    if (wait == WaitHandle.WaitTimeout) throw new TimeoutException("No render event for 1000 ms");
                    wakeups++;
                }
                long drainedTick = Stopwatch.GetTimestamp();
                ulong finalPosition = 0, finalQpc = 0;
                int finalClockHr = clock == null ? unchecked((int)0x80004002) : clock.GetPosition(out finalPosition, out finalQpc);
                Log.Add("STREAM_DRAINED submitted=" + sent + " frames; events=" + wakeups + "; legacy post-Start elapsed=" + elapsed.ElapsedMilliseconds + " ms");
                Log.Add("PREFILL frames=" + prefilled + "; padding after prefill=" + prefillPadding + "; padding before Start=" + beforeStartPadding + "; prefill-to-start ms=" + PlaybackTelemetry.Milliseconds(startTick - prefillTick, Stopwatch.Frequency).ToString("F3"));
                Log.Add("TIMING Start-call ms=" + PlaybackTelemetry.Milliseconds(startReturnTick - startTick, Stopwatch.Frequency).ToString("F3") + "; start-entry-to-drain ms=" + PlaybackTelemetry.Milliseconds(drainedTick - startTick, Stopwatch.Frequency).ToString("F3") + "; last-submit-to-drain ms=" + PlaybackTelemetry.Milliseconds(drainedTick - lastSubmitTick, Stopwatch.Frequency).ToString("F3") + "; start-entry QPC=" + startTick);
                Log.Add(telemetry.Summary());
                Log.Add("CLOCK first position=" + initialPosition + "; QPC100ns=" + initialQpc + "; HRESULT=0x" + initialClockHr.ToString("X8") + "; final position=" + finalPosition + "; QPC100ns=" + finalQpc + "; HRESULT=0x" + finalClockHr.ToString("X8"));
                if (clockFrequency > 0 && initialClockHr >= 0 && finalClockHr >= 0 && finalPosition >= initialPosition)
                    Log.Add("CLOCK position delta ms=" + ((finalPosition - initialPosition) * 1000.0 / clockFrequency).ToString("F3") + " (device/API clock, not acoustic timing; S_FALSE readings are approximate)");
                Succeeded = true;
            }
            catch (Exception ex) { Log.Add("ERROR " + ex.GetType().Name + ": " + ex.Message); }
            finally
            {
                if (!ready) Ready.Signal();
                if (started)
                {
                    int hr = client.Stop();
                    Log.Add("STOP HRESULT=0x" + hr.ToString("X8"));
                    if (hr < 0) Succeeded = false;
                }
                Native.Release(clock); Native.Release(render); Native.Release(client);
                if (mix != IntPtr.Zero) Marshal.FreeCoTaskMem(mix);
                Native.Release(device); Native.Release(enumerator);
                audioEvent.Dispose();
                Log.Add("RELEASED stream resources; AUDIBLE=UNCONFIRMED; SYNC=NOT_MEASURED");
            }
        }
    }
    internal static class Program
    {
        internal static int[] Select(string text, IList<Endpoint> devices, bool allowSingle)
        {
            string[] parts = text.Split(',');
            List<int> indexes = new List<int>();
            foreach (string part in parts)
            {
                int index;
                string token = part.Trim();
                if (!int.TryParse(token, out index))
                {
                    index = -1;
                    for (int i = 0; i < devices.Count; i++)
                        if (String.Equals(devices[i].Id, token, StringComparison.OrdinalIgnoreCase)) { index = i; break; }
                }
                if (index < 0 || index >= devices.Count)
                    throw new ArgumentException("Selection must contain valid comma-separated endpoint indexes or exact IDs");
                if (indexes.Contains(index)) throw new ArgumentException("Duplicate endpoint selection");
                if (devices[index].State != 1) throw new ArgumentException("Endpoint " + index + " is not active");
                indexes.Add(index);
            }
            if (indexes.Count < (allowSingle ? 1 : 2)) throw new ArgumentException("Select at least two active endpoints (or use --allow-single for diagnostics)");
            if (indexes.Count > 8) throw new ArgumentException("Probe is limited to eight endpoints");
            return indexes.ToArray();
        }
        private static int RunCalibrate(string[] args)
        {
            if (args.Length != 3 || args[1] != "--outputs" || String.IsNullOrWhiteSpace(args[2]))
                throw new ArgumentException("Use --calibrate --outputs ID,ID");
            string[] ids = args[2].Split(',');
            List<CalibrationMeasurement> results = AcousticCalibration.Measure(ids);
            bool allGood = true;
            foreach (CalibrationMeasurement item in results)
            {
                allGood &= item.Reliable;
                Console.WriteLine("CALIBRATE {0} | arrivalMs={1:F1} | snr={2:F2} | delayMs={3} | {4}",
                    item.EndpointId, item.ArrivalMs, item.Snr, item.RecommendedDelayMs, item.Note);
            }
            return allGood ? 0 : 3;
        }
        [MTAThread]
        private static int Main(string[] args)
        {
            try
            {
                if (args.Length > 0 && args[0] == "--route") return RouteCommand.Run(args);
                if (args.Length > 0 && args[0] == "--calibrate") return RunCalibrate(args);
                if (args.Length == 1 && args[0] == "--self-test") return SelfTests.Run();
                if (args.Length > 0 && args[0] == "--watch") return WatchCommand.Run(args);
                if (args.Length == 0 || (args.Length == 1 && args[0] == "--help"))
                {
                    Console.WriteLine("OmniAudio | One Source. Multiple Outputs.\n--list\n--play INDEX_OR_ID,INDEX_OR_ID [--seconds 1..10] [--allow-single]\n--interactive [--seconds 1..10]\n--watch [--seconds 1..3600]\n--route --source ID_OR_default --outputs ID,ID [--seconds 1..86400] [--process PID]\n--calibrate --outputs ID,ID\n--self-test\nTone: 440 Hz at -34 dBFS peak. Live route copies existing source audio at 25% gain.\nSource remains directly audible; forwarded controls do not alter it.\nLower physical volume before listening. Ctrl+C stops. No master-volume/default-device changes.\nAPI success does not confirm audible output; acoustic synchronization is unmeasured.");
                    return 0;
                }
                bool list = false, interactive = false, single = false;
                int seconds = 3;
                string selection = null;
                for (int i = 0; i < args.Length; i++)
                {
                    switch (args[i])
                    {
                        case "--list": list = true; break;
                        case "--interactive": interactive = true; break;
                        case "--allow-single": single = true; break;
                        case "--play": if (++i >= args.Length) throw new ArgumentException("Missing endpoint indexes"); selection = args[i]; break;
                        case "--seconds": if (++i >= args.Length || !int.TryParse(args[i], out seconds) || seconds < 1 || seconds > 10) throw new ArgumentException("seconds must be 1..10"); break;
                        default: throw new ArgumentException("Unknown option: " + args[i]);
                    }
                }
                if ((list ? 1 : 0) + (interactive ? 1 : 0) + (selection != null ? 1 : 0) != 1)
                    throw new ArgumentException("Choose exactly one of --list, --play or --interactive");
                List<Endpoint> devices = Devices.Enumerate();
                Console.WriteLine("Render endpoint snapshot (indexes are valid only for this enumeration):");
                for (int i = 0; i < devices.Count; i++)
                    Console.WriteLine("[{0}] {1} | {2}\n    {3}", i, Endpoint.StateName(devices[i].State), devices[i].Name, devices[i].Id);
                if (list) { Devices.InspectActiveVolumes(devices); EndpointDiagnostics.Inspect(devices); return 0; }
                if (interactive) { Console.Write("Select two or more ACTIVE indexes, comma separated (blank cancels): "); selection = Console.ReadLine(); if (String.IsNullOrWhiteSpace(selection)) return 0; }
                int[] selected = Select(selection, devices, single);
                Console.WriteLine("Playing {0} seconds, 440 Hz, -34 dBFS peak on {1} explicitly selected endpoint(s). Ctrl+C stops.", seconds, selected.Length);
                using (ManualResetEvent cancel = new ManualResetEvent(false))
                using (ManualResetEvent gate = new ManualResetEvent(false))
                using (CountdownEvent ready = new CountdownEvent(selected.Length))
                {
                    ConsoleCancelEventHandler handler = delegate(object sender, ConsoleCancelEventArgs e) { e.Cancel = true; cancel.Set(); };
                    Console.CancelKeyPress += handler;
                    List<Thread> threads = new List<Thread>();
                    List<Playback> streams = new List<Playback>();
                    try
                    {
                        foreach (int index in selected)
                        {
                            Playback stream = new Playback { Endpoint = devices[index], Seconds = seconds, Ready = ready, StartGate = gate, Cancel = cancel };
                            Thread thread = new Thread(stream.Run);
                            thread.SetApartmentState(ApartmentState.MTA);
                            thread.Start(); threads.Add(thread); streams.Add(stream);
                        }
                        if (!ready.Wait(15000)) { Console.WriteLine("Initialization deadline exceeded; cancelling."); cancel.Set(); }
                        gate.Set();
                        foreach (Thread thread in threads) thread.Join();
                        int completed = 0;
                        foreach (Playback stream in streams)
                        {
                            Console.WriteLine("RESULT " + stream.Endpoint.Name + " | " + stream.Endpoint.Id);
                            foreach (string line in stream.Log) Console.WriteLine("  " + line);
                            if (stream.Succeeded) completed++;
                        }
                        Console.WriteLine("API streams completed: {0}/{1}. Audible output requires human confirmation; synchronization is not implemented.", completed, streams.Count);
                        if (cancel.WaitOne(0)) return 130;
                        return completed == streams.Count ? 0 : 3;
                    }
                    finally
                    {
                        cancel.Set(); gate.Set();
                        foreach (Thread thread in threads) thread.Join();
                        Console.CancelKeyPress -= handler;
                    }
                }
            }
            catch (ArgumentException ex) { Console.Error.WriteLine("INPUT ERROR: " + ex.Message); return 2; }
            catch (Exception ex) { Console.Error.WriteLine("ERROR " + ex.GetType().Name + ": " + ex.Message); return 1; }
        }
    }
}
