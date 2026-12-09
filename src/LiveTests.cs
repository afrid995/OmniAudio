using System;
using System.Threading;

namespace OmniAudio
{
    internal static class LiveTests
    {
        private static int assertions;
        private static void Check(bool value, string name)
        {
            assertions++; if (!value) throw new InvalidOperationException("LIVE TEST: " + name);
        }
        internal static int Run()
        {
            assertions = 0;
            StereoQueue queue = new StereoQueue(64);
            float[] sequence = new float[128]; for (int i = 0; i < sequence.Length; i++) sequence[i] = i;
            Check(queue.Write(sequence, 64), "capacity accepted");
            Check(!queue.Write(sequence, 1) && queue.Dropped == 1, "overflow drops new samples");
            queue.Consume(60); Check(queue.Write(sequence, 60), "wraparound accepted");
            Check(queue.Peek(0, 0) == 120 && queue.Peek(4, 0) == 0 && queue.Peek(63, 1) == 119, "wrapped ordering");
            queue.Consume(64); Check(queue.Count == 0, "drained queue");
            bool feedback = false;
            try { new RoutingConfiguration("source", new OutputOptions[] { new OutputOptions("SOURCE", 1, false, 0) }); }
            catch (ArgumentException) { feedback = true; }
            Check(feedback, "case insensitive feedback rejection");
            Check(typeof(IAgileObject).IsAssignableFrom(typeof(ProcessActivationCallback)), "activation callback advertises agility");
            Check(System.Runtime.InteropServices.Marshal.OffsetOf(typeof(PropVariant), "BlobPointer").ToInt32() == 16, "x64 activation blob pointer offset");
            bool duplicate = false;
            try { new RoutingConfiguration(null, new OutputOptions[] { new OutputOptions("one", 1, false, 0), new OutputOptions("ONE", 1, false, 0) }); }
            catch (ArgumentException) { duplicate = true; }
            Check(duplicate, "duplicate rejection");
            StereoQueue dspQueue = new StereoQueue(48000);
            float[] constant = new float[20000]; for (int i = 0; i < constant.Length; i++) constant[i] = 0.5f;
            dspQueue.Write(constant, 10000);
            LiveProcessor dsp = new LiveProcessor(dspQueue);
            float[] rendered = new float[4000];
            dsp.Fill(rendered, 2000, new OutputOptions("test", 1, false, 0), 0.5f, false, true);
            Check(Math.Abs(rendered[3998] - 0.25f) < 0.001, "gain and normalized resampling");
            Check(Math.Abs(rendered[0]) < 0.001, "startup gain ramp");
            Check(Math.Abs(dsp.CorrectionPpm) <= 1000, "bounded adaptive correction");
            dsp.Fill(rendered, 1000, new OutputOptions("test", 1, true, 0), 1, false, true);
            Check(Math.Abs(rendered[1998]) < 0.001, "mute ramp settles");
            dsp.Fill(rendered, 1000, new OutputOptions("test", 1, false, 0), 1, true, true);
            Check(dspQueue.Count == 0 && rendered[1998] == 0, "pause flushes old audio");
            dspQueue.Write(constant, 10000);
            dsp.Fill(rendered, 1000, new OutputOptions("test", 1, false, 1000), 1, false, false);
            Check(rendered[1998] == 0 && dspQueue.Count == 10000, "delay waits for reserve");
            StereoQueue tailQueue = new StereoQueue(12000); tailQueue.Write(constant, 10000);
            LiveProcessor tail = new LiveProcessor(tailQueue);
            for (int i = 0; i < 12; i++) tail.Fill(rendered, 1000, new OutputOptions("tail", 1, false, 0), 1, false, false);
            Check(tail.StarvedFrames > 0 && tailQueue.Count == 0, "starvation discards stale tail before restart");
            // Concurrent producer/consumer verify actual ordered payload across many wraps.
            StereoQueue concurrent = new StereoQueue(256);
            int failure = 0;
            Thread producer = new Thread(delegate()
            {
                float[] pair = new float[2];
                for (int i = 1; i <= 20000; i++) { pair[0] = i; pair[1] = -i; while (!concurrent.Write(pair, 1)) Thread.Yield(); }
            });
            producer.IsBackground = true; producer.Start();
            DateTime deadline = DateTime.UtcNow.AddSeconds(10);
            for (int i = 1; i <= 20000; i++)
            {
                while (concurrent.Count == 0 && DateTime.UtcNow < deadline) Thread.Yield();
                if (concurrent.Count == 0) { failure = 1; break; }
                if (concurrent.Peek(0, 0) != i || concurrent.Peek(0, 1) != -i) failure = 1;
                concurrent.Consume(1);
            }
            Check(producer.Join(1000) && failure == 0, "SPSC publication and ordered stereo");
            bool badEq = false;
            try { new OutputOptions("eq", 1, false, 0, 13, 0, 0); } catch (ArgumentOutOfRangeException) { badEq = true; }
            Check(badEq, "EQ out of range rejected");
            StereoQueue eqQueue = new StereoQueue(48000);
            float[] bass = new float[20000];
            for (int i = 0; i < 10000; i++) { float s = 0.25f * (float)Math.Sin(2.0 * Math.PI * 100.0 * i / 48000.0); bass[i * 2] = s; bass[i * 2 + 1] = s; }
            eqQueue.Write(bass, 10000);
            LiveProcessor eqFlat = new LiveProcessor(eqQueue);
            float[] flatOut = new float[4000];
            eqFlat.Fill(flatOut, 2000, new OutputOptions("eq", 1, false, 0, 0, 0, 0), 1, false, false);
            StereoQueue eqBoostQueue = new StereoQueue(48000); eqBoostQueue.Write(bass, 10000);
            LiveProcessor eqBoost = new LiveProcessor(eqBoostQueue);
            float[] boostOut = new float[4000];
            eqBoost.Fill(boostOut, 2000, new OutputOptions("eq", 1, false, 0, 6, 0, 0), 1, false, false);
            double flatPeak = 0, boostPeak = 0;
            for (int i = 2000; i < 4000; i++) { flatPeak = Math.Max(flatPeak, Math.Abs(flatOut[i])); boostPeak = Math.Max(boostPeak, Math.Abs(boostOut[i])); }
            Check(boostPeak > flatPeak * 1.4, "3-band EQ low shelf boosts 100 Hz signal");
            float[] chirp = AcousticCalibration.CreateChirp(48000, 12000, 0.02f);
            float[] rec = new float[48000];
            Array.Copy(chirp, 0, rec, 2400, chirp.Length);
            double snr;
            double offsetMs = AcousticCalibration.FindOffsetMs(rec, chirp, 48000, out snr);
            Check(Math.Abs(offsetMs - 50.0) < 0.1 && snr > 10.0, "acoustic chirp cross-correlation detects 50 ms lag");
            Console.WriteLine("LIVE DSP TEST PASS: " + assertions + " checks; bounded queues, feedback rejection, resampling/gain, EQ, calibration, pause/mute/delay and concurrent payload ordering. Synthetic only.");
            return assertions;
        }
    }
}
