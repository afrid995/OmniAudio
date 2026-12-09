using System;
using System.Threading;

namespace OmniAudio
{
    // Single producer / single consumer. Only the consumer moves read; overflow drops
    // the NEW packet, so the producer never overwrites a sample being read.
    internal sealed class StereoQueue
    {
        private readonly float[] samples;
        private readonly int capacity;
        private long written, read, dropped;
        internal StereoQueue(int frames)
        {
            if (frames < 64 || frames > 48000 * 4) throw new ArgumentOutOfRangeException("frames");
            capacity = frames; samples = new float[frames * 2];
        }
        internal int Count { get { return (int)(Volatile.Read(ref written) - Volatile.Read(ref read)); } }
        internal long Dropped { get { return Interlocked.Read(ref dropped); } }
        internal bool Write(float[] source, int frames)
        {
            if (frames < 0 || frames > source.Length / 2) throw new ArgumentOutOfRangeException("frames");
            long head = written;
            if (frames > capacity - (head - Volatile.Read(ref read))) { Interlocked.Add(ref dropped, frames); return false; }
            int first = Math.Min(frames, capacity - (int)(head % capacity));
            Array.Copy(source, 0, samples, (int)(head % capacity) * 2, first * 2);
            Array.Copy(source, first * 2, samples, 0, (frames - first) * 2);
            Volatile.Write(ref written, head + frames);
            return true;
        }
        internal float Peek(int offset, int channel)
        {
            return samples[(int)((read + offset) % capacity) * 2 + channel];
        }
        internal void Consume(int frames)
        {
            if (frames < 0 || frames > Count) throw new ArgumentOutOfRangeException("frames");
            Volatile.Write(ref read, read + frames);
        }
    }

    internal sealed class OutputOptions
    {
        internal readonly string Id;
        internal readonly float Gain;
        internal readonly bool Muted;
        internal readonly int DelayMs;
        internal readonly float EqLowDb;
        internal readonly float EqMidDb;
        internal readonly float EqHighDb;
        internal OutputOptions(string id, float gain, bool muted, int delayMs) : this(id, gain, muted, delayMs, 0, 0, 0) { }
        internal OutputOptions(string id, float gain, bool muted, int delayMs, float eqLowDb, float eqMidDb, float eqHighDb)
        {
            if (String.IsNullOrWhiteSpace(id)) throw new ArgumentException("Endpoint ID required");
            if (Single.IsNaN(gain) || gain < 0 || gain > 1) throw new ArgumentOutOfRangeException("gain");
            if (delayMs < 0 || delayMs > 2000) throw new ArgumentOutOfRangeException("delayMs");
            if (Single.IsNaN(eqLowDb) || eqLowDb < -12 || eqLowDb > 12) throw new ArgumentOutOfRangeException("eqLowDb");
            if (Single.IsNaN(eqMidDb) || eqMidDb < -12 || eqMidDb > 12) throw new ArgumentOutOfRangeException("eqMidDb");
            if (Single.IsNaN(eqHighDb) || eqHighDb < -12 || eqHighDb > 12) throw new ArgumentOutOfRangeException("eqHighDb");
            Id = id; Gain = gain; Muted = muted; DelayMs = delayMs;
            EqLowDb = eqLowDb; EqMidDb = eqMidDb; EqHighDb = eqHighDb;
        }
    }

    internal sealed class BiquadBand
    {
        private double b0 = 1, b1, b2, a1, a2;
        private readonly double[] z1 = new double[2];
        private readonly double[] z2 = new double[2];
        private bool active;
        private float lastDb = Single.NaN;
        internal void Configure(int kind, double freqHz, double q, float db)
        {
            if (Math.Abs(db - lastDb) < 0.01f) return;
            lastDb = db;
            if (Math.Abs(db) < 0.05f) { active = false; b0 = 1; b1 = 0; b2 = 0; a1 = 0; a2 = 0; return; }
            double a = Math.Pow(10.0, db / 40.0);
            double w0 = 2.0 * Math.PI * freqHz / 48000.0;
            double cos = Math.Cos(w0), sin = Math.Sin(w0);
            double alpha = sin / (2.0 * q);
            double a0;
            if (kind == 0) // Low shelf
            {
                double twoSqrtAAlpha = 2.0 * Math.Sqrt(a) * alpha;
                a0 = (a + 1) + (a - 1) * cos + twoSqrtAAlpha;
                b0 = (a * ((a + 1) - (a - 1) * cos + twoSqrtAAlpha)) / a0;
                b1 = (2 * a * ((a - 1) - (a + 1) * cos)) / a0;
                b2 = (a * ((a + 1) - (a - 1) * cos - twoSqrtAAlpha)) / a0;
                a1 = (-2 * ((a - 1) + (a + 1) * cos)) / a0;
                a2 = ((a + 1) + (a - 1) * cos - twoSqrtAAlpha) / a0;
            }
            else if (kind == 1) // Peaking mid
            {
                a0 = 1.0 + alpha / a;
                b0 = (1.0 + alpha * a) / a0;
                b1 = (-2.0 * cos) / a0;
                b2 = (1.0 - alpha * a) / a0;
                a1 = (-2.0 * cos) / a0;
                a2 = (1.0 - alpha / a) / a0;
            }
            else // High shelf
            {
                double twoSqrtAAlpha = 2.0 * Math.Sqrt(a) * alpha;
                a0 = (a + 1) - (a - 1) * cos + twoSqrtAAlpha;
                b0 = (a * ((a + 1) + (a - 1) * cos + twoSqrtAAlpha)) / a0;
                b1 = (-2 * a * ((a - 1) + (a + 1) * cos)) / a0;
                b2 = (a * ((a + 1) + (a - 1) * cos - twoSqrtAAlpha)) / a0;
                a1 = (2 * ((a - 1) - (a + 1) * cos)) / a0;
                a2 = ((a + 1) - (a - 1) * cos - twoSqrtAAlpha) / a0;
            }
            active = true;
        }
        internal void Reset() { z1[0] = 0; z1[1] = 0; z2[0] = 0; z2[1] = 0; }
        internal double Process(double x, int channel)
        {
            if (!active) return x;
            double y = b0 * x + z1[channel];
            z1[channel] = b1 * x - a1 * y + z2[channel];
            z2[channel] = b2 * x - a2 * y;
            return y;
        }
    }

    internal sealed class LiveProcessor
    {
        private const int Phases = 256, Taps = 16;
        private static readonly float[] coefficients = MakeCoefficients();
        private readonly StereoQueue queue;
        private readonly BiquadBand lowEq = new BiquadBand();
        private readonly BiquadBand midEq = new BiquadBand();
        private readonly BiquadBand highEq = new BiquadBand();
        private double position = 7, correction;
        private float gain;
        private bool primed;
        private int previousDelay = -1;
        internal long StarvedFrames, ResyncFrames, ClippedSamples;
        internal double CorrectionPpm { get { return correction * 1000000; } }
        internal LiveProcessor(StereoQueue queue) { this.queue = queue; }
        private static float[] MakeCoefficients()
        {
            float[] table = new float[Phases * Taps];
            for (int p = 0; p < Phases; p++)
            {
                double sum = 0;
                for (int t = 0; t < Taps; t++)
                {
                    double x = t - 7 - p / (double)Phases;
                    double sinc = Math.Abs(x) < 1e-9 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x);
                    double window = 0.5 + 0.5 * Math.Cos(Math.PI * x / 8);
                    table[p * Taps + t] = (float)(sinc * window); sum += sinc * window;
                }
                for (int t = 0; t < Taps; t++) table[p * Taps + t] /= (float)sum;
            }
            return table;
        }
        internal void Fill(float[] destination, int frames, OutputOptions options, float master, bool paused, bool adaptive)
        {
            if (frames < 0 || frames > destination.Length / 2) throw new ArgumentOutOfRangeException("frames");
            Array.Clear(destination, 0, frames * 2);
            // Target includes an 80 ms jitter reserve plus the requested extra delay.
            int target = 3840 + options.DelayMs * 48;
            if (paused)
            {
                queue.Consume(queue.Count); primed = false; gain = 0; position = 7;
                lowEq.Reset(); midEq.Reset(); highEq.Reset(); return;
            }
            lowEq.Configure(0, 120.0, 0.707, options.EqLowDb);
            midEq.Configure(1, 1000.0, 1.0, options.EqMidDb);
            highEq.Configure(2, 6000.0, 0.707, options.EqHighDb);
            if (previousDelay != options.DelayMs) { primed = false; previousDelay = options.DelayMs; }
            int queued = queue.Count;
            if (queued > target + 12000)
            {
                int skip = queued - target;
                queue.Consume(skip); ResyncFrames += skip; position = 7; primed = false;
            }
            if (!primed)
            {
                if (queue.Count < target + frames + Taps) return;
                int excess = queue.Count - target - frames - Taps;
                if (excess > 0) { queue.Consume(excess); ResyncFrames += excess; }
                primed = true; position = 7; gain = 0;
            }
            // Low bandwidth bounded occupancy servo. This is drift compensation, not
            // measured acoustic alignment. The device clock is reported independently.
            double desired = adaptive ? Math.Max(-0.001, Math.Min(0.001, (queue.Count - target - frames) / 48000.0 * 0.003)) : 0;
            correction += (desired - correction) * 0.01;
            float requested = options.Muted ? 0 : options.Gain * master;
            for (int i = 0; i < frames; i++)
            {
                int center = (int)position;
                if (queue.Count <= center + 8)
                {
                    StarvedFrames += frames - i; primed = false; gain = 0;
                    // Do not replay a stale tail when a silent source starts again.
                    queue.Consume(queue.Count); position = 7; break;
                }
                int phase = Math.Min(Phases - 1, (int)((position - center) * Phases));
                gain += Math.Max(-1f / 960, Math.Min(1f / 960, requested - gain));
                for (int channel = 0; channel < 2; channel++)
                {
                    double sample = 0;
                    for (int tap = 0; tap < Taps; tap++) sample += queue.Peek(center - 7 + tap, channel) * coefficients[phase * Taps + tap];
                    sample = highEq.Process(midEq.Process(lowEq.Process(sample, channel), channel), channel);
                    sample *= gain;
                    if (Double.IsNaN(sample) || Double.IsInfinity(sample)) sample = 0;
                    if (sample > 1 || sample < -1) ClippedSamples++;
                    destination[i * 2 + channel] = (float)Math.Max(-1, Math.Min(1, sample));
                }
                position += 1 + correction;
                int consumed = (int)position - 7;
                if (consumed > 0) { queue.Consume(consumed); position -= consumed; }
            }
        }
    }
}
