using System;
using System.Threading;

namespace OmniAudio
{
    internal static class RouteCommand
    {
        internal static int Run(string[] args)
        {
            string source = null, destinations = null; int seconds = 30, processId = 0;
            for (int i = 1; i < args.Length; i += 2)
            {
                if (i + 1 >= args.Length) throw new ArgumentException("Missing route option value");
                if (args[i] == "--source") source = args[i + 1] == "default" ? null : args[i + 1];
                else if (args[i] == "--outputs") destinations = args[i + 1];
                else if (args[i] == "--process") { if (!Int32.TryParse(args[i + 1], out processId) || processId < 1) throw new ArgumentException("Positive process ID required"); }
                else if (args[i] == "--seconds") { if (!Int32.TryParse(args[i + 1], out seconds) || seconds < 1 || seconds > 86400) throw new ArgumentException("Route duration 1..86400 seconds"); }
                else throw new ArgumentException("Unknown route option " + args[i]);
            }
            if (String.IsNullOrWhiteSpace(destinations)) throw new ArgumentException("--outputs requires explicit endpoint IDs");
            string[] ids = destinations.Split(','); OutputOptions[] options = new OutputOptions[ids.Length];
            for (int i = 0; i < ids.Length; i++) options[i] = new OutputOptions(ids[i], 0.5f, false, 0);
            using (EndpointManager manager = new EndpointManager())
            {
                manager.WaitForInitial(5000);
                using (LiveRouter router = new LiveRouter(manager, new RoutingConfiguration(source, options, processId)))
                {
                    Console.WriteLine("LIVE ROUTE UTC=" + DateTime.UtcNow.ToString("O") + "; duration=" + seconds + "; forwarded gain=0.25; source=" + (source ?? "default multimedia"));
                    Console.WriteLine("Source remains directly audible. No default/endpoint volume changes. Acoustic synchronization UNMEASURED.");
                    int cancelled = 0;
                    ConsoleCancelEventHandler handler = delegate(object sender, ConsoleCancelEventArgs e) { e.Cancel = true; Interlocked.Exchange(ref cancelled, 1); };
                    Console.CancelKeyPress += handler;
                    try
                    {
                        for (int second = 0; second < seconds && Volatile.Read(ref cancelled) == 0; second++)
                        {
                            Thread.Sleep(1000);
                            Console.WriteLine("t={0} source={1} state={2} captured={3} nonzero={4} peak={5:F4} discontinuities={6} error={7}", second + 1, router.ResolvedSource, router.Status, router.CapturedFrames, router.NonzeroSamples, router.CapturePeak, router.Discontinuities, router.Error);
                            foreach (LiveOutput output in router.Outputs)
                            {
                                LiveProcessor dsp = output.Processor;
                                Console.WriteLine("OUTPUT {0} state={1} native={2} frames={3} queue={4} dropped={5} starved={6} correctionPpm={7:F2} clockPpm={8:F2} error={9}", output.Options.Id, output.Status, output.Format, output.SubmittedFrames, output.Queue.Count, output.Queue.Dropped, dsp == null ? 0 : dsp.StarvedFrames, dsp == null ? 0 : dsp.CorrectionPpm, output.ClockPpm, output.Error);
                            }
                        }
                    }
                    finally { Console.CancelKeyPress -= handler; }
                    bool good = router.Status == "Capturing" && router.Outputs.Length > 0;
                    foreach (LiveOutput output in router.Outputs) good &= output.Status == "Rendering" && output.SubmittedFrames > 0;
                    router.RequestStop();
                    string signalNote = router.CapturedFrames > 0 ? "SIGNAL=DETECTED" : "SIGNAL=SILENT_SOURCE";
                    Console.WriteLine("API=" + (good ? "PASS" : "FAIL") + "; " + signalNote + "; AUDIBILITY=UNCONFIRMED; cleanup checked on disposal");
                    return Volatile.Read(ref cancelled) != 0 ? 130 : good ? 0 : 3;
                }
            }
        }
    }
}
