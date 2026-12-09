using System;
using System.Diagnostics;

namespace OmniAudio
{
    internal sealed class PlaybackTelemetry
    {
        private readonly uint[] initialPadding = new uint[16];
        private int samples;
        internal uint FirstPadding;
        internal int StartupEmpty, LaterEmptyWhileFeeding;
        internal long MaximumServiceGapTicks;
        private long previousTick;
        internal static double Milliseconds(long ticks, long frequency)
        {
            if (frequency <= 0) throw new ArgumentOutOfRangeException("frequency");
            return ticks * 1000.0 / frequency;
        }
        internal void Observe(uint padding, bool feeding, long tick)
        {
            if (samples == 0)
            {
                FirstPadding = padding;
                if (feeding && padding == 0) StartupEmpty++;
            }
            else
            {
                MaximumServiceGapTicks = Math.Max(MaximumServiceGapTicks, tick - previousTick);
                if (feeding && padding == 0) LaterEmptyWhileFeeding++;
            }
            if (samples < initialPadding.Length) initialPadding[samples] = padding;
            samples++;
            previousTick = tick;
        }
        internal string Summary()
        {
            string[] values = new string[Math.Min(samples, initialPadding.Length)];
            for (int i = 0; i < values.Length; i++) values[i] = initialPadding[i].ToString();
            return "padding samples=" + samples + "; first=" + FirstPadding + "; startup-empty=" + StartupEmpty +
                "; later-empty-while-feeding=" + LaterEmptyWhileFeeding + "; max service gap ms=" +
                Milliseconds(MaximumServiceGapTicks, Stopwatch.Frequency).ToString("F3") +
                "; first16=[" + String.Join(",", values) + "] (observations, not acoustic underrun proof)";
        }
    }
}
