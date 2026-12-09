using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace OmniAudio
{
    // Every instance, including disposal, is confined to its owning MTA thread.
    internal sealed class LiveAudioSession : IDisposable
    {
        private IMMDeviceEnumerator enumerator;
        private IMMDevice device;
        internal IAudioClient Client;
        internal IAudioCaptureClient Capture;
        internal IAudioRenderClient Render;
        internal IAudioClock Clock;
        internal readonly EventWaitHandle Ready = new EventWaitHandle(false, EventResetMode.AutoReset);
        internal uint Capacity;
        internal string NativeFormat;
        internal ulong ClockFrequency;
        private bool started;
        internal LiveAudioSession(string endpointId, bool capture) : this(endpointId, capture, 0) { }
        internal LiveAudioSession(string endpointId, bool capture, int processId)
        {
            IntPtr mix = IntPtr.Zero, requested = IntPtr.Zero;
            try
            {
                Guid iid; object value;
                if (capture && processId > 0)
                {
                    Client = ProcessCapture.Activate(processId);
                    NativeFormat = "Process tree capture, requested 48000 Hz stereo float32";
                }
                else
                {
                enumerator = (IMMDeviceEnumerator)new DeviceEnumerator();
                Native.Check(enumerator.GetDevice(endpointId, out device), "Resolve live endpoint");
                uint state; Native.Check(device.GetState(out state), "Read live state");
                if (state != 1) throw new InvalidOperationException("Selected endpoint is not active");
                iid = typeof(IAudioClient).GUID;
                Native.Check(device.Activate(ref iid, 23, IntPtr.Zero, out value), "Activate live audio");
                Client = (IAudioClient)value;
                Native.Check(Client.GetMixFormat(out mix), "Read native mix format");
                NativeFormat = AudioFormat.Read(mix).ToString();
                }
                // Canonical stereo float48k; Windows shared audio engine performs documented
                // sample-rate/channel/PCM conversion to and from each endpoint's mix format.
                requested = Marshal.AllocCoTaskMem(18);
                byte[] wave = new byte[18];
                wave[0] = 3; wave[2] = 2;
                Buffer.BlockCopy(BitConverter.GetBytes(48000), 0, wave, 4, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(384000), 0, wave, 8, 4);
                wave[12] = 8; wave[14] = 32;
                Marshal.Copy(wave, 0, requested, 18);
                uint flags = 0x88040000U | (capture ? 0x00020000U : 0U);
                Native.Check(Client.Initialize(0, flags, 1000000, 0, requested, IntPtr.Zero), "Initialize converted shared stream");
                Native.Check(Client.SetEventHandle(Ready.SafeWaitHandle.DangerousGetHandle()), "Set live event");
                Native.Check(Client.GetBufferSize(out Capacity), "Read live buffer size");
                if (Capacity == 0 || Capacity > 192000) throw new NotSupportedException("Live buffer outside bounded allocation");
                iid = capture ? typeof(IAudioCaptureClient).GUID : typeof(IAudioRenderClient).GUID;
                Native.Check(Client.GetService(ref iid, out value), "Get live buffer service");
                if (capture) Capture = (IAudioCaptureClient)value; else Render = (IAudioRenderClient)value;
                if (!capture)
                {
                    iid = typeof(IAudioClock).GUID;
                    Native.Check(Client.GetService(ref iid, out value), "Get live clock"); Clock = (IAudioClock)value;
                    Native.Check(Clock.GetFrequency(out ClockFrequency), "Get live clock frequency");
                }
            }
            catch { Dispose(); throw; }
            finally { if (mix != IntPtr.Zero) Marshal.FreeCoTaskMem(mix); if (requested != IntPtr.Zero) Marshal.FreeCoTaskMem(requested); }
        }
        internal void Start() { Native.Check(Client.Start(), "Start live stream"); started = true; }
        public void Dispose()
        {
            int stop = 0;
            try { if (started) stop = Client.Stop(); }
            finally
            {
                Native.Release(Clock); Native.Release(Capture); Native.Release(Render);
                Native.Release(Client); Native.Release(device); Native.Release(enumerator); Ready.Dispose();
                Clock = null; Capture = null; Render = null; Client = null; device = null; enumerator = null;
            }
            Native.Check(stop, "Stop live stream");
        }
    }
}
