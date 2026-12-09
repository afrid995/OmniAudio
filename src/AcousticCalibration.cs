using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace OmniAudio
{
    internal sealed class CalibrationMeasurement
    {
        internal string EndpointId;
        internal double ArrivalMs;
        internal double Snr;
        internal int RecommendedDelayMs;
        internal bool Reliable;
        internal string Note;
    }

    internal static class AcousticCalibration
    {
        internal static float[] CreateChirp(int rate, int frames, float peak)
        {
            float[] chirp = new float[frames];
            double duration = frames / (double)rate;
            double f0 = 300.0, f1 = 3000.0;
            for (int i = 0; i < frames; i++)
            {
                double t = i / (double)rate;
                double fade = Math.Min(1.0, Math.Min(i, frames - 1 - i) / (rate * 0.015));
                double phase = 2.0 * Math.PI * (f0 * t + 0.5 * (f1 - f0) * t * t / duration);
                chirp[i] = (float)(peak * fade * Math.Sin(phase));
            }
            return chirp;
        }

        internal static double FindOffsetMs(float[] recorded, float[] reference, int rate, out double snr)
        {
            if (recorded == null || reference == null || rate <= 0 || recorded.Length < reference.Length)
            {
                snr = 0; return 0;
            }
            // Downsample by 4 (12 kHz) for fast bounded cross-correlation, then refine +-8 samples at full rate.
            int step = 4;
            int maxLag = recorded.Length - reference.Length;
            int bestCoarse = 0;
            double bestVal = -1, sumSq = 0;
            int count = 0;
            for (int lag = 0; lag <= maxLag; lag += step)
            {
                double acc = 0;
                for (int j = 0; j < reference.Length; j += step) acc += recorded[lag + j] * reference[j];
                double abs = Math.Abs(acc);
                sumSq += abs * abs; count++;
                if (abs > bestVal) { bestVal = abs; bestCoarse = lag; }
            }
            double rms = count > 0 ? Math.Sqrt(sumSq / count) : 0;
            int bestLag = bestCoarse;
            double fineBest = -1;
            int lo = Math.Max(0, bestCoarse - 8), hi = Math.Min(maxLag, bestCoarse + 8);
            for (int lag = lo; lag <= hi; lag++)
            {
                double acc = 0;
                for (int j = 0; j < reference.Length; j++) acc += recorded[lag + j] * reference[j];
                double abs = Math.Abs(acc);
                if (abs > fineBest) { fineBest = abs; bestLag = lag; }
            }
            snr = rms > 1e-12 ? fineBest / rms : 0;
            return bestLag * 1000.0 / rate;
        }

        internal static List<CalibrationMeasurement> Measure(string[] endpointIds)
        {
            if (endpointIds == null || endpointIds.Length < 1 || endpointIds.Length > 8)
                throw new ArgumentException("Select one to eight active endpoints to calibrate");
            const int rate = 48000;
            float[] chirp = CreateChirp(rate, rate / 4, 0.02f); // 250 ms, -34 dBFS
            List<CalibrationMeasurement> results = new List<CalibrationMeasurement>();
            IMMDeviceEnumerator enumerator = null;
            IMMDevice micDevice = null;
            IAudioClient micClient = null;
            IAudioCaptureClient micCapture = null;
            IntPtr requested = IntPtr.Zero;
            EventWaitHandle micReady = new EventWaitHandle(false, EventResetMode.AutoReset);
            try
            {
                enumerator = (IMMDeviceEnumerator)new DeviceEnumerator();
                int micHr = enumerator.GetDefaultAudioEndpoint(1, 1, out micDevice);
                if (micHr < 0 || micDevice == null)
                    throw new InvalidOperationException("No active default microphone available for acoustic measurement");
                uint micState; Native.Check(micDevice.GetState(out micState), "Read microphone state");
                if (micState != 1) throw new InvalidOperationException("Default microphone is not active");
                Guid iid = typeof(IAudioClient).GUID; object obj;
                Native.Check(micDevice.Activate(ref iid, 23, IntPtr.Zero, out obj), "Activate microphone");
                micClient = (IAudioClient)obj;
                requested = AllocStereoFloat48k();
                Native.Check(micClient.Initialize(0, 0x88040000U, 1000000, 0, requested, IntPtr.Zero), "Initialize microphone capture");
                Native.Check(micClient.SetEventHandle(micReady.SafeWaitHandle.DangerousGetHandle()), "Set microphone event");
                uint micCap; Native.Check(micClient.GetBufferSize(out micCap), "Get microphone buffer");
                iid = typeof(IAudioCaptureClient).GUID;
                Native.Check(micClient.GetService(ref iid, out obj), "Get microphone capture service");
                micCapture = (IAudioCaptureClient)obj;

                foreach (string id in endpointIds)
                {
                    CalibrationMeasurement item = new CalibrationMeasurement { EndpointId = id };
                    try
                    {
                        float[] recorded = CaptureDuringChirp(micClient, micCapture, micReady, id, chirp, rate);
                        double snr;
                        double offsetMs = FindOffsetMs(recorded, chirp, rate, out snr);
                        item.ArrivalMs = offsetMs;
                        item.Snr = snr;
                        item.Reliable = snr >= 4.0;
                        item.Note = item.Reliable ? "OK" : "LOW_SNR (background noise or inaudible)";
                    }
                    catch (Exception ex) { item.Reliable = false; item.Note = ex.Message; }
                    results.Add(item);
                }
                double slowest = 0; bool anyReliable = false;
                foreach (CalibrationMeasurement item in results)
                    if (item.Reliable) { slowest = Math.Max(slowest, item.ArrivalMs); anyReliable = true; }
                if (anyReliable)
                {
                    foreach (CalibrationMeasurement item in results)
                        if (item.Reliable) item.RecommendedDelayMs = Math.Max(0, Math.Min(2000, (int)Math.Round(slowest - item.ArrivalMs)));
                }
                return results;
            }
            finally
            {
                if (requested != IntPtr.Zero) Marshal.FreeCoTaskMem(requested);
                Native.Release(micCapture); Native.Release(micClient); Native.Release(micDevice); Native.Release(enumerator);
                micReady.Dispose();
            }
        }

        private static float[] CaptureDuringChirp(IAudioClient micClient, IAudioCaptureClient micCapture, EventWaitHandle micReady, string endpointId, float[] chirp, int rate)
        {
            const int totalFrames = 48000 * 2; // 2 seconds max window
            float[] mono = new float[totalFrames];
            int captured = 0;
            Native.Check(micClient.Reset(), "Reset microphone");
            Native.Check(micClient.Start(), "Start microphone");
            try
            {
                using (LiveAudioSession render = new LiveAudioSession(endpointId, false))
                {
                    float[] stereo = new float[render.Capacity * 2];
                    int sent = 0;
                    render.Start();
                    while (captured < totalFrames)
                    {
                        if (sent < chirp.Length)
                        {
                            uint pad; Native.Check(render.Client.GetCurrentPadding(out pad), "Calibration padding");
                            int avail = Math.Min((int)(render.Capacity - pad), chirp.Length - sent);
                            if (avail > 0)
                            {
                                for (int i = 0; i < avail; i++) { stereo[i * 2] = chirp[sent + i]; stereo[i * 2 + 1] = chirp[sent + i]; }
                                IntPtr ptr; Native.Check(render.Render.GetBuffer((uint)avail, out ptr), "Calibration GetBuffer");
                                Marshal.Copy(stereo, 0, ptr, avail * 2);
                                Native.Check(render.Render.ReleaseBuffer((uint)avail, 0), "Calibration ReleaseBuffer");
                                sent += avail;
                            }
                        }
                        micReady.WaitOne(50);
                        uint packet; Native.Check(micCapture.GetNextPacketSize(out packet), "Calibration mic packet");
                        while (packet != 0 && captured < totalFrames)
                        {
                            IntPtr data; uint count, flags; ulong pos, qpc;
                            Native.Check(micCapture.GetBuffer(out data, out count, out flags, out pos, out qpc), "Calibration mic GetBuffer");
                            try
                            {
                                int take = Math.Min((int)count, totalFrames - captured);
                                if ((flags & 2) == 0 && take > 0)
                                {
                                    float[] temp = new float[take * 2];
                                    Marshal.Copy(data, temp, 0, take * 2);
                                    for (int i = 0; i < take; i++) mono[captured + i] = 0.5f * (temp[i * 2] + temp[i * 2 + 1]);
                                }
                                captured += take;
                            }
                            finally { Native.Check(micCapture.ReleaseBuffer(count), "Calibration mic ReleaseBuffer"); }
                            Native.Check(micCapture.GetNextPacketSize(out packet), "Calibration mic next packet");
                        }
                    }
                }
            }
            finally { micClient.Stop(); }
            return mono;
        }

        private static IntPtr AllocStereoFloat48k()
        {
            IntPtr requested = Marshal.AllocCoTaskMem(18);
            byte[] wave = new byte[18];
            wave[0] = 3; wave[2] = 2;
            Buffer.BlockCopy(BitConverter.GetBytes(48000), 0, wave, 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(384000), 0, wave, 8, 4);
            wave[12] = 8; wave[14] = 32;
            Marshal.Copy(wave, 0, requested, 18);
            return requested;
        }
    }
}
