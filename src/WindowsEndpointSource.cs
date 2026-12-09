using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace OmniAudio
{
    internal interface IEndpointSource : IDisposable
    {
        void Start(Action changed);
        EndpointSnapshot Read();
    }

    // No COM calls, locks, waits, logging or user event handlers in callback context.
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public sealed class EndpointNotificationSink : IMMNotificationClient
    {
        private Action changed;
        internal EndpointNotificationSink(Action changed) { this.changed = changed; }
        internal void Disable() { Interlocked.Exchange(ref changed, null); }
        private int Signal()
        {
            Action action = Volatile.Read(ref changed);
            if (action != null)
            {
                // Never propagate a managed exception across this COM callback boundary.
                try { action(); } catch (ObjectDisposedException) { }
            }
            return 0;
        }
        public int OnDeviceStateChanged(string id, uint state) { return Signal(); }
        public int OnDeviceAdded(string id) { return Signal(); }
        public int OnDeviceRemoved(string id) { return Signal(); }
        public int OnDefaultDeviceChanged(int flow, int role, string id) { return flow == 0 || flow == 2 ? Signal() : 0; }
        public int OnPropertyValueChanged(string id, PropertyKey key) { return Signal(); }
    }

    internal sealed class WindowsEndpointSource : IEndpointSource
    {
        private IMMDeviceEnumerator enumerator;
        private EndpointNotificationSink sink;
        private IntPtr callbackPointer;
        private bool registered;
        private int owner;

        public void Start(Action changed)
        {
            if (enumerator != null) throw new InvalidOperationException("Source already started");
            owner = Thread.CurrentThread.ManagedThreadId;
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.MTA) throw new InvalidOperationException("Endpoint source requires MTA");
            enumerator = (IMMDeviceEnumerator)new DeviceEnumerator();
            if (changed == null) return; // Read-only one-shot enumeration uses the same implementation.
            sink = new EndpointNotificationSink(changed);
            callbackPointer = Marshal.GetComInterfaceForObject(sink, typeof(IMMNotificationClient));
            Native.Check(enumerator.RegisterEndpointNotificationCallback(callbackPointer), "RegisterEndpointNotificationCallback");
            registered = true;
        }
        private void CheckOwner()
        {
            if (owner != Thread.CurrentThread.ManagedThreadId) throw new InvalidOperationException("COM source accessed from non-owner thread");
        }
        private static string ReadString(IPropertyStore store, string guid, uint id, string fallback, List<string> errors, string label)
        {
            PropVariant value = new PropVariant();
            try
            {
                PropertyKey key = new PropertyKey { Format = new Guid(guid), Id = id };
                int hr = store.GetValue(ref key, out value);
                if (hr < 0) errors.Add(label + " HRESULT=0x" + hr.ToString("X8"));
                else if (value.Type == 31) return Marshal.PtrToStringUni(value.Pointer) ?? fallback;
                return fallback;
            }
            finally { Native.PropVariantClear(ref value); }
        }
        private static uint? ReadForm(IPropertyStore store, List<string> errors, string label)
        {
            PropVariant value = new PropVariant();
            try
            {
                PropertyKey key = new PropertyKey { Format = new Guid("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E"), Id = 0 };
                int hr = store.GetValue(ref key, out value);
                if (hr < 0) errors.Add(label + " form factor HRESULT=0x" + hr.ToString("X8"));
                return hr >= 0 && value.Type == 19 ? (uint?)value.UInt32 : null;
            }
            finally { Native.PropVariantClear(ref value); }
        }
        public EndpointSnapshot Read()
        {
            CheckOwner();
            if (enumerator == null) throw new InvalidOperationException("Source not started");
            IMMDeviceCollection collection = null;
            List<EndpointInfo> endpoints = new List<EndpointInfo>();
            List<string> errors = new List<string>();
            bool incomplete = false;
            string[] defaults = new string[3];
            try
            {
                Native.Check(enumerator.EnumAudioEndpoints(0, 15, out collection), "EnumAudioEndpoints");
                uint count;
                Native.Check(collection.GetCount(out count), "GetCount");
                for (uint i = 0; i < count; i++)
                {
                    IMMDevice device = null;
                    IPropertyStore store = null;
                    string id = "index " + i;
                    try
                    {
                        Native.Check(collection.Item(i, out device), "Item");
                        Native.Check(device.GetId(out id), "GetId");
                        uint state;
                        Native.Check(device.GetState(out state), "GetState");
                        string name = "(friendly name unavailable)", description = null, adapter = null, bus = null;
                        uint? form = null;
                        int hr = device.OpenPropertyStore(0, out store);
                        if (hr >= 0)
                        {
                            name = ReadString(store, "A45C254E-DF1C-4EFD-8020-67D146A850E0", 14, name, errors, id + " name");
                            description = ReadString(store, "A45C254E-DF1C-4EFD-8020-67D146A850E0", 2, null, errors, id + " description");
                            adapter = ReadString(store, "026E516E-B814-414B-83CD-856D6FEF4822", 2, null, errors, id + " adapter");
                            bus = ReadString(store, "A45C254E-DF1C-4EFD-8020-67D146A850E0", 24, null, errors, id + " enumerator");
                            form = ReadForm(store, errors, id);
                        }
                        else errors.Add(id + " property store HRESULT=0x" + hr.ToString("X8"));
                        endpoints.Add(new EndpointInfo(id, name, state, description, adapter, bus, form));
                    }
                    catch (COMException ex) { incomplete = true; errors.Add(id + ": " + ex.Message); }
                    finally { Native.Release(store); Native.Release(device); }
                }
                for (int role = 0; role < 3; role++)
                {
                    IMMDevice device = null;
                    try
                    {
                        int hr = enumerator.GetDefaultAudioEndpoint(0, role, out device);
                        if (hr == unchecked((int)0x80070490)) continue; // E_NOTFOUND: legitimate null default.
                        Native.Check(hr, "GetDefaultAudioEndpoint role " + role);
                        Native.Check(device.GetId(out defaults[role]), "Default GetId");
                    }
                    catch (COMException ex) { incomplete = true; errors.Add(ex.Message); }
                    finally { Native.Release(device); }
                }
                return new EndpointSnapshot(0, DateTime.UtcNow, incomplete, endpoints, defaults, errors);
            }
            finally { Native.Release(collection); }
        }
        public void Dispose()
        {
            if (owner == 0) return;
            CheckOwner();
            if (sink != null) sink.Disable();
            int unregister = 0;
            try
            {
                if (registered) unregister = enumerator.UnregisterEndpointNotificationCallback(callbackPointer);
            }
            finally
            {
                // Release enumerator before the explicit CCW ref even if unregister failed.
                Native.Release(enumerator); enumerator = null; registered = false;
                if (callbackPointer != IntPtr.Zero) { Marshal.Release(callbackPointer); callbackPointer = IntPtr.Zero; }
                GC.KeepAlive(sink); sink = null;
            }
            Native.Check(unregister, "UnregisterEndpointNotificationCallback");
        }
    }
}
