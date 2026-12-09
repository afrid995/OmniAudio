using System;
using System.Runtime.InteropServices;

namespace OmniAudio
{
    internal sealed class AudioFormat
    {
        internal int Rate, Channels, Bits, ValidBits, Block;
        internal bool Floating;
        internal static AudioFormat Read(IntPtr pointer)
        {
            int tag = (ushort)Marshal.ReadInt16(pointer, 0);
            AudioFormat f = new AudioFormat();
            f.Channels = (ushort)Marshal.ReadInt16(pointer, 2);
            f.Rate = Marshal.ReadInt32(pointer, 4);
            f.Block = (ushort)Marshal.ReadInt16(pointer, 12);
            f.Bits = (ushort)Marshal.ReadInt16(pointer, 14);
            f.ValidBits = f.Bits;
            if (tag == 0xFFFE)
            {
                if ((ushort)Marshal.ReadInt16(pointer, 16) < 22) throw new NotSupportedException("Truncated extensible format");
                f.ValidBits = (ushort)Marshal.ReadInt16(pointer, 18);
                Guid sub = (Guid)Marshal.PtrToStructure(IntPtr.Add(pointer, 24), typeof(Guid));
                if (sub == new Guid("00000001-0000-0010-8000-00aa00389b71")) tag = 1;
                else if (sub == new Guid("00000003-0000-0010-8000-00aa00389b71")) tag = 3;
                else throw new NotSupportedException("Unsupported mix subformat " + sub);
            }
            f.Floating = tag == 3;
            if (tag != 1 && tag != 3) throw new NotSupportedException("Unsupported mix format tag " + tag);
            f.Validate();
            return f;
        }
        internal void Validate()
        {
            if (Rate < 8000 || Rate > 192000 || Channels < 1 || Channels > 8 ||
                Block != Channels * (Bits / 8) || ValidBits < 1 || ValidBits > Bits ||
                (Floating ? Bits != 32 || ValidBits != 32 : Bits != 16 && Bits != 24 && Bits != 32))
                throw new NotSupportedException("Mix format outside probe bounds (8-192 kHz, 1-8 channels, float32 or PCM16/24/32)");
        }
        public override string ToString()
        {
            return Rate + " Hz, " + Channels + " channels, " + (Floating ? "float" : "PCM") + Bits + "/" + ValidBits;
        }
    }
    internal static class Signal
    {
        // 440 Hz, 0.02 peak (-34 dBFS), 20 ms fades; no volume settings are changed.
        internal static byte[] Create(AudioFormat format, int seconds)
        {
            format.Validate();
            if (seconds < 1 || seconds > 10) throw new ArgumentOutOfRangeException("seconds");
            int frames = checked(format.Rate * seconds);
            byte[] data = new byte[checked(frames * format.Block)];
            int width = format.Bits / 8;
            for (int i = 0; i < frames; i++)
            {
                double fade = Math.Min(1.0, Math.Min(i, frames - 1 - i) / (format.Rate * 0.020));
                double sample = 0.02 * fade * Math.Sin(2.0 * Math.PI * 440.0 * i / format.Rate);
                byte[] encoded;
                if (format.Floating) encoded = BitConverter.GetBytes((float)sample);
                else
                {
                    long maximum = (1L << (format.ValidBits - 1)) - 1;
                    int value = (int)((long)Math.Round(sample * maximum) << (format.Bits - format.ValidBits));
                    encoded = BitConverter.GetBytes(value);
                }
                for (int ch = 0; ch < format.Channels; ch++)
                    Buffer.BlockCopy(encoded, 0, data, i * format.Block + ch * width, width);
            }
            return data;
        }
    }
}
