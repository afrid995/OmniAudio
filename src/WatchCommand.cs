using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace OmniAudio
{
    internal static class WatchCommand
    {
        internal static int ParseSeconds(string[] args)
        {
            int seconds = 30;
            if (args.Length == 1 && args[0] == "--watch") return seconds;
            if (args.Length != 3 || args[0] != "--watch" || args[1] != "--seconds" ||
                !int.TryParse(args[2], out seconds) || seconds < 1 || seconds > 3600)
                throw new ArgumentException("Use --watch [--seconds 1..3600]");
            return seconds;
        }
        internal static void Print(EndpointSnapshot snapshot, EndpointSnapshot previous)
        {
            Console.WriteLine("SNAPSHOT version={0}; observed UTC={1:o}; stale={2}; endpoints={3}", snapshot.Version, snapshot.ObservedUtc, snapshot.IsStale, snapshot.Endpoints.Count);
            Dictionary<string, EndpointInfo> old = new Dictionary<string, EndpointInfo>(StringComparer.OrdinalIgnoreCase);
            if (previous != null) foreach (EndpointInfo info in previous.Endpoints) old[info.Id] = info;
            foreach (EndpointInfo info in snapshot.Endpoints)
            {
                EndpointInfo before;
                bool existed = old.TryGetValue(info.Id, out before);
                if (previous == null || !existed || !info.SameAs(before))
                    Console.WriteLine("  {0} {1} | {2} | {3} | adapter={4}; enumerator={5}; form={6}",
                        previous == null ? "INITIAL" : existed ? "CHANGED" : "ADDED", Endpoint.StateName(info.State), info.Name, info.Id,
                        info.Adapter ?? "unavailable", info.Enumerator ?? "unavailable", info.FormFactor.HasValue ? info.FormFactor.ToString() : "unavailable");
                old.Remove(info.Id);
            }
            foreach (EndpointInfo removed in old.Values) Console.WriteLine("  REMOVED " + removed.Id + " | " + removed.Name);
            string[] roles = { "Console", "Multimedia", "Communications" };
            for (int i = 0; i < 3; i++)
                if (previous == null || snapshot.DefaultIds[i] != previous.DefaultIds[i])
                    Console.WriteLine("  DEFAULT {0}: {1}", roles[i], snapshot.DefaultIds[i] ?? "(none; see errors if unavailable)");
            foreach (string error in snapshot.Errors) Console.WriteLine("  WARNING " + error);
        }
        internal static int Run(string[] args)
        {
            int seconds = ParseSeconds(args);
            using (ManualResetEvent cancel = new ManualResetEvent(false))
            {
                ConsoleCancelEventHandler handler = delegate(object sender, ConsoleCancelEventArgs e) { e.Cancel = true; cancel.Set(); };
                Console.CancelKeyPress += handler;
                EndpointManager manager = null;
                bool wasCancelled = false;
                EndpointSnapshot final = null;
                try
                {
                    manager = new EndpointManager();
                    manager.WaitForInitial(10000);
                    Console.WriteLine("WATCH active for {0}s. Read-only notifications; no playback or settings changes. Ctrl+C stops.", seconds);
                    Stopwatch elapsed = Stopwatch.StartNew();
                    EndpointSnapshot previous = null;
                    do
                    {
                        EndpointSnapshot snapshot = manager.Snapshot;
                        if (previous == null || snapshot.Version != previous.Version) { Print(snapshot, previous); previous = snapshot; }
                        if (cancel.WaitOne(100)) { wasCancelled = true; break; }
                    } while (elapsed.Elapsed.TotalSeconds < seconds);
                    final = manager.Snapshot;
                    if (previous == null || final.Version != previous.Version) Print(final, previous);
                }
                finally
                {
                    try { if (manager != null) manager.Dispose(); }
                    finally { Console.CancelKeyPress -= handler; }
                }
                Console.WriteLine("WATCH STOP callbacks={0}; refreshes={1}; cleanup={2}", manager.NotificationCount, manager.RefreshCount, manager.ShutdownError ?? "completed");
                if (wasCancelled) return 130;
                return final.IsStale || manager.ShutdownError != null ? 3 : 0;
            }
        }
    }
}
