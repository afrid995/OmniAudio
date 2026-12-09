using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace OmniAudio
{
    internal static class EndpointDiagnostics
    {
        private static void Property(IPropertyStore store, string label, string guid, uint id)
        {
            PropertyKey key = new PropertyKey { Format = new Guid(guid), Id = id };
            PropVariant value = new PropVariant();
            try
            {
                int hr = store.GetValue(ref key, out value);
                string text = "unavailable (VT=" + value.Type + ")";
                if (hr < 0) text = "HRESULT=0x" + hr.ToString("X8");
                else if (value.Type == 31) text = Marshal.PtrToStringUni(value.Pointer);
                else if (value.Type == 19) text = value.UInt32.ToString();
                Console.WriteLine("  {0}: {1}", label, text);
            }
            finally { Native.PropVariantClear(ref value); }
        }
        internal static void Inspect(IList<Endpoint> endpoints)
        {
            IMMDeviceEnumerator enumerator = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new DeviceEnumerator();
                string[] roles = { "Console", "Multimedia", "Communications" };
                for (int role = 0; role < roles.Length; role++)
                {
                    IMMDevice device = null;
                    try
                    {
                        int hr = enumerator.GetDefaultAudioEndpoint(0, role, out device);
                        string id = "unavailable";
                        if (hr >= 0) hr = device.GetId(out id);
                        Console.WriteLine("DEFAULT {0}: {1}; HRESULT=0x{2:X8}", roles[role], id, hr);
                    }
                    finally { Native.Release(device); }
                }
                foreach (Endpoint endpoint in endpoints)
                {
                    if (endpoint.State != 1) continue;
                    Console.WriteLine("DETAIL " + endpoint.Name + " | " + endpoint.Id);
                    IMMDevice device = null;
                    IPropertyStore store = null;
                    try
                    {
                        Native.Check(enumerator.GetDevice(endpoint.Id, out device), "GetDevice");
                        Native.Check(device.OpenPropertyStore(0, out store), "OpenPropertyStore");
                        Property(store, "Device description", "A45C254E-DF1C-4EFD-8020-67D146A850E0", 2);
                        Property(store, "Enumerator", "A45C254E-DF1C-4EFD-8020-67D146A850E0", 24);
                        Property(store, "Interface friendly name", "026E516E-B814-414B-83CD-856D6FEF4822", 2);
                        Property(store, "Device instance ID", "78C34FC8-104A-4ACA-9EA4-524D52996E57", 256);
                        Property(store, "Form factor (1=Speakers, 3=Headphones, 8=HDMI, 9=UnknownDigitalPassthrough)", "1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E", 0);
                        Property(store, "Physical speaker mask", "1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E", 3);
                        Property(store, "Association", "1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E", 2);
                        Format(device);
                        Topology(device);
                    }
                    catch (Exception ex) { Console.WriteLine("  INSPECTION ERROR: " + ex.Message); }
                    finally { Native.Release(store); Native.Release(device); }
                }
            }
            finally { Native.Release(enumerator); }
        }
        private static void Format(IMMDevice device)
        {
            IAudioClient client = null;
            IntPtr mix = IntPtr.Zero, closest = IntPtr.Zero;
            try
            {
                Guid iid = typeof(IAudioClient).GUID;
                object value;
                Native.Check(device.Activate(ref iid, 23, IntPtr.Zero, out value), "Activate IAudioClient");
                client = (IAudioClient)value;
                Native.Check(client.GetMixFormat(out mix), "GetMixFormat");
                AudioFormat format = AudioFormat.Read(mix);
                int supported = client.IsFormatSupported(0, mix, out closest);
                long period, minimum;
                int periodResult = client.GetDevicePeriod(out period, out minimum);
                Console.WriteLine("  Mix: {0}; block={1}; shared format HRESULT=0x{2:X8}", format, format.Block, supported);
                Console.WriteLine("  Period HRESULT=0x{0:X8}; default={1} x100ns; minimum={2} x100ns", periodResult, period, minimum);
            }
            catch (Exception ex) { Console.WriteLine("  FORMAT ERROR: " + ex.Message); }
            finally { if (closest != IntPtr.Zero) Marshal.FreeCoTaskMem(closest); if (mix != IntPtr.Zero) Marshal.FreeCoTaskMem(mix); Native.Release(client); }
        }
        private static void Topology(IMMDevice device)
        {
            IDeviceTopology topology = null;
            try
            {
                Guid iid = typeof(IDeviceTopology).GUID;
                object value;
                Native.Check(device.Activate(ref iid, 23, IntPtr.Zero, out value), "Activate IDeviceTopology");
                topology = (IDeviceTopology)value;
                uint count;
                Native.Check(topology.GetConnectorCount(out count), "GetConnectorCount");
                Console.WriteLine("  Connectors: " + count);
                for (uint i = 0; i < count; i++)
                {
                    IConnector connector = null;
                    try
                    {
                        Native.Check(topology.GetConnector(i, out connector), "GetConnector");
                        int type, flow;
                        bool connected;
                        Native.Check(connector.GetType(out type), "Connector.GetType");
                        Native.Check(connector.GetDataFlow(out flow), "Connector.GetDataFlow");
                        Native.Check(connector.IsConnected(out connected), "Connector.IsConnected");
                        Console.WriteLine("  Connector {0}: type={1}; flow={2}; connected={3}", i, type, flow, connected);
                        if (connected)
                        {
                            string id;
                            int hr = connector.GetDeviceIdConnectedTo(out id);
                            Console.WriteLine("    Connected device: {0}; HRESULT=0x{1:X8}", id, hr);
                        }
                    }
                    finally { Native.Release(connector); }
                }
            }
            catch (Exception ex) { Console.WriteLine("  TOPOLOGY UNAVAILABLE: " + ex.Message); }
            finally { Native.Release(topology); }
        }
    }
}
