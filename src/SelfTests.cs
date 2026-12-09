using System;
using System.Runtime.InteropServices;

namespace OmniAudio
{
    internal static class SelfTests
    {
        private static int checks;
        private static void Assert(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("TEST FAILED: " + name);
            checks++;
        }
        private static void Reject(Action action, string name)
        {
            bool rejected = false;
            try { action(); } catch (ArgumentException) { rejected = true; } catch (NotSupportedException) { rejected = true; }
            Assert(rejected, name);
        }
        internal static int Run()
        {
            checks = 0;
            checks += EndpointManagerTests.Run();
            checks += LiveTests.Run();
            PlaybackTelemetry timing = new PlaybackTelemetry();
            timing.Observe(0, true, 100);
            timing.Observe(20, true, 110);
            timing.Observe(0, true, 140);
            timing.Observe(0, false, 150);
            Assert(timing.StartupEmpty == 1 && timing.LaterEmptyWhileFeeding == 1, "startup starvation separated from later feeding and normal drain");
            Assert(timing.MaximumServiceGapTicks == 30, "service gap excludes initial timestamp");
            Assert(Math.Abs(PlaybackTelemetry.Milliseconds(1090000, 10000000) - 109.0) < 0.00001, "QPC ticks converted with frequency, not 100ns assumption");
            Reject(delegate { PlaybackTelemetry.Milliseconds(1, 0); }, "invalid clock frequency");
            Endpoint[] reordered = { new Endpoint { Id = "endpoint-B", State = 1 }, new Endpoint { Id = "endpoint-A", State = 1 } };
            Assert(Program.Select("endpoint-A,endpoint-B", reordered, false)[0] == 1, "ID selection survives reordered enumeration");
            Reject(delegate { Program.Select("endpoint-A,1", reordered, false); }, "ID/index alias duplicate rejected");
            Reject(delegate { Program.Select("missing-id", reordered, true); }, "missing ID rejected without default fallback");
            Endpoint[] endpoints = { new Endpoint { State = 1 }, new Endpoint { State = 1 }, new Endpoint { State = 8 } };
            Assert(Program.Select("0, 1", endpoints, false).Length == 2, "two active outputs");
            Assert(Program.Select("1", endpoints, true)[0] == 1, "explicit single diagnostic");
            Reject(delegate { Program.Select("0", endpoints, false); }, "single rejected by default");
            Reject(delegate { Program.Select("0,0", endpoints, false); }, "duplicates rejected");
            Reject(delegate { Program.Select("0,2", endpoints, false); }, "inactive rejected");
            Reject(delegate { Program.Select("-1,0", endpoints, false); }, "negative rejected");
            Reject(delegate { Program.Select("0,3", endpoints, false); }, "out of bounds rejected");
            Reject(delegate { Program.Select("0,x", endpoints, false); }, "malformed rejected");
            Reject(delegate { Program.Select("", endpoints, false); }, "empty rejected");
            foreach (int rate in new int[] { 44100, 48000 })
            foreach (int bits in new int[] { 16, 24, 32 })
            {
                AudioFormat format = new AudioFormat { Rate = rate, Channels = 2, Bits = bits, ValidBits = bits, Block = 2 * bits / 8 };
                byte[] signal = Signal.Create(format, 1);
                Assert(signal.Length == rate * format.Block, "PCM duration and block alignment");
                long peak = 0;
                for (int i = 0; i < rate; i++)
                {
                    int offset = i * format.Block;
                    int value = 0;
                    for (int b = 0; b < bits / 8; b++)
                    {
                        Assert(signal[offset + b] == signal[offset + bits / 8 + b], "channel consistency");
                        value |= signal[offset + b] << (b * 8);
                    }
                    value = (value << (32 - bits)) >> (32 - bits);
                    peak = Math.Max(peak, Math.Abs((long)value));
                    if (i == 0 || i == rate - 1) Assert(value == 0, "fade endpoints");
                }
                double normalized = peak / (double)((1L << (bits - 1)) - 1);
                Assert(normalized > 0.019 && normalized < 0.0201, "PCM peak -34 dBFS");
            }
            AudioFormat floating = new AudioFormat { Rate = 48000, Channels = 1, Bits = 32, ValidBits = 32, Block = 4, Floating = true };
            byte[] tone = Signal.Create(floating, 1);
            int crossings = 0;
            float previous = 0, maximum = 0;
            for (int i = 0; i < 48000; i++)
            {
                float sample = BitConverter.ToSingle(tone, i * 4);
                Assert(!Single.IsNaN(sample) && !Single.IsInfinity(sample), "finite float");
                if (previous <= 0 && sample > 0) crossings++;
                previous = sample; maximum = Math.Max(maximum, Math.Abs(sample));
            }
            Assert(crossings == 440, "440 Hz frequency");
            Assert(maximum > 0.0199 && maximum <= 0.02001, "float amplitude");
            Assert(BitConverter.ToSingle(tone, 0) == 0 && BitConverter.ToSingle(tone, tone.Length - 4) == 0, "float fades");
            Reject(delegate { Signal.Create(floating, 0); }, "zero duration");
            Reject(delegate { Signal.Create(floating, 11); }, "excessive duration");
            IntPtr memory = Marshal.AllocCoTaskMem(40);
            try
            {
                byte[] wave = new byte[40];
                Buffer.BlockCopy(BitConverter.GetBytes((ushort)0xFFFE), 0, wave, 0, 2);
                Buffer.BlockCopy(BitConverter.GetBytes((ushort)2), 0, wave, 2, 2);
                Buffer.BlockCopy(BitConverter.GetBytes(48000), 0, wave, 4, 4);
                Buffer.BlockCopy(BitConverter.GetBytes((ushort)8), 0, wave, 12, 2);
                Buffer.BlockCopy(BitConverter.GetBytes((ushort)32), 0, wave, 14, 2);
                Buffer.BlockCopy(BitConverter.GetBytes((ushort)22), 0, wave, 16, 2);
                Buffer.BlockCopy(BitConverter.GetBytes((ushort)24), 0, wave, 18, 2);
                Buffer.BlockCopy(new Guid("00000001-0000-0010-8000-00aa00389b71").ToByteArray(), 0, wave, 24, 16);
                Marshal.Copy(wave, 0, memory, 40);
                AudioFormat extensible = AudioFormat.Read(memory);
                Assert(extensible.ValidBits == 24 && extensible.Bits == 32 && !extensible.Floating, "extensible PCM parsed");
                byte[] padded = Signal.Create(extensible, 1);
                for (int i = 0; i < padded.Length; i += 4) Assert(padded[i] == 0, "PCM24 left aligned in 32 bits");
                Marshal.WriteInt16(memory, 16, 10);
                Reject(delegate { AudioFormat.Read(memory); }, "short extensible structure rejected");
                Marshal.WriteInt16(memory, 16, 22);
                Marshal.WriteInt32(memory, 24, 99);
                Reject(delegate { AudioFormat.Read(memory); }, "unknown subtype rejected");
            }
            finally { Marshal.FreeCoTaskMem(memory); }
            Assert(Marshal.SizeOf(typeof(PropVariant)) == 24, "x64 PROPVARIANT layout");
            floating.Block = 2;
            Reject(delegate { floating.Validate(); }, "bad alignment rejected");
            Console.WriteLine("SELF-TEST PASS: " + checks + " assertions; selection and stable IDs, timing classification/units, PCM/float encoding, fades, frequency, extensible formats, ABI layout. No hardware exercised.");
            return 0;
        }
    }
}
