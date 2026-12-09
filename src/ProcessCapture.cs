using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace OmniAudio
{
    // Free-threaded marshaler supplied through ICustomQueryInterface so Windows can
    // invoke activation completion from its MTA. Lifetime extends past completion.
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public sealed class ProcessActivationCallback : IActivateAudioInterfaceCompletionHandler, IAgileObject, ICustomQueryInterface, IDisposable
    {
        private IntPtr marshaler;
        internal readonly ManualResetEvent Completed = new ManualResetEvent(false);
        internal ProcessActivationCallback() { Native.Check(Native.CoCreateFreeThreadedMarshaler(IntPtr.Zero, out marshaler), "Create activation marshaler"); }
        public int ActivateCompleted(IActivateAudioInterfaceAsyncOperation operation) { Completed.Set(); return 0; }
        public CustomQueryInterfaceResult GetInterface(ref Guid iid, out IntPtr pointer)
        {
            pointer = IntPtr.Zero;
            if (iid != new Guid("00000003-0000-0000-C000-000000000046")) return CustomQueryInterfaceResult.NotHandled;
#if NET
            return Marshal.QueryInterface(marshaler, in iid, out pointer) >= 0 ? CustomQueryInterfaceResult.Handled : CustomQueryInterfaceResult.Failed;
#else
            return Marshal.QueryInterface(marshaler, ref iid, out pointer) >= 0 ? CustomQueryInterfaceResult.Handled : CustomQueryInterfaceResult.Failed;
#endif
        }
        public void Dispose() { if (marshaler != IntPtr.Zero) Marshal.Release(marshaler); marshaler = IntPtr.Zero; Completed.Dispose(); }
    }
    internal static class ProcessCapture
    {
        internal static IAudioClient Activate(int processId)
        {
            if (processId <= 0 || processId == System.Diagnostics.Process.GetCurrentProcess().Id) throw new ArgumentException("Select another running process");
            // Verify existence now. PID reuse after process exit is handled by the caller:
            // process mode stops on exit rather than attaching to a future process.
            using (System.Diagnostics.Process target = System.Diagnostics.Process.GetProcessById(processId))
                if (target.HasExited) throw new ArgumentException("Selected process has exited");
            IntPtr blob = Marshal.AllocCoTaskMem(12);
            IActivateAudioInterfaceAsyncOperation operation = null;
            using (ProcessActivationCallback callback = new ProcessActivationCallback())
            {
                try
                {
                    Marshal.WriteInt32(blob, 0, 1); // PROCESS_LOOPBACK activation
                    Marshal.WriteInt32(blob, 4, processId);
                    Marshal.WriteInt32(blob, 8, 0); // INCLUDE_TARGET_PROCESS_TREE
                    PropVariant parameters = new PropVariant { Type = 65, UInt32 = 12, BlobPointer = blob }; // VT_BLOB
                    Guid iid = typeof(IAudioClient).GUID;
                    Native.Check(Native.ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref iid, ref parameters, callback, out operation), "Activate process capture");
                    // Async activation has no cancellation API. The desktop worker process
                    // is externally bounded; do not free callback/parameters while in flight.
                    callback.Completed.WaitOne();
                    int result; object value;
                    Native.Check(operation.GetActivateResult(out result, out value), "Read process activation result");
                    if (result < 0) { Native.Release(value); Native.Check(result, "Process capture activation"); }
                    return (IAudioClient)value;
                }
                finally { Native.Release(operation); Marshal.FreeCoTaskMem(blob); GC.KeepAlive(callback); }
            }
        }
    }
}
