using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OmniAudio
{
    internal static class EndpointManagerTests
    {
        private static int checks;
        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("MANAGER TEST FAILED: " + message);
            checks++;
        }
        private static void Eventually(Func<bool> condition, string message)
        {
            Assert(SpinWait.SpinUntil(condition, 5000), message);
        }
        private static EndpointSnapshot Sample(string name, uint state, bool present)
        {
            EndpointInfo[] devices = present ? new EndpointInfo[] { new EndpointInfo("device-A", name, state, "description", "adapter", "test", 3) } : new EndpointInfo[0];
            return new EndpointSnapshot(0, DateTime.UtcNow, false, devices,
                new string[] { present ? "device-A" : null, present ? "device-A" : null, null }, new string[0]);
        }
        private sealed class FakeState
        {
            internal EndpointSnapshot Data = Sample("A", 1, true);
            internal Action Notify;
            internal Action DuringRead;
            internal int FailRead, Starts, Disposes, Reads, Owner, WrongThread;
            internal void Change(EndpointSnapshot data)
            {
                Volatile.Write(ref Data, data);
                Action signal = Volatile.Read(ref Notify);
                if (signal != null) signal();
            }
        }
        // Fault-injection test source only. Never used to claim physical hardware compatibility.
        private sealed class FakeSource : IEndpointSource
        {
            private readonly FakeState state;
            private int owner;
            internal FakeSource(FakeState state) { this.state = state; }
            public void Start(Action changed)
            {
                owner = Thread.CurrentThread.ManagedThreadId;
                state.Owner = owner;
                if (Thread.CurrentThread.GetApartmentState() != ApartmentState.MTA) Interlocked.Increment(ref state.WrongThread);
                Volatile.Write(ref state.Notify, changed);
                Interlocked.Increment(ref state.Starts);
            }
            public EndpointSnapshot Read()
            {
                if (Thread.CurrentThread.ManagedThreadId != owner) Interlocked.Increment(ref state.WrongThread);
                Interlocked.Increment(ref state.Reads);
                if (Volatile.Read(ref state.FailRead) != 0) throw new InvalidOperationException("Injected enumeration failure");
                EndpointSnapshot result = Volatile.Read(ref state.Data);
                Action inject = Interlocked.Exchange(ref state.DuringRead, null);
                if (inject != null) inject();
                return result;
            }
            public void Dispose()
            {
                if (Thread.CurrentThread.ManagedThreadId != owner) Interlocked.Increment(ref state.WrongThread);
                Interlocked.Increment(ref state.Disposes);
            }
        }
        internal static int Run()
        {
            checks = 0;
            List<EndpointInfo> devices = new List<EndpointInfo> { new EndpointInfo("id", "original", 1, null, null, null, null) };
            string[] defaults = { "id", null, null };
            List<string> errors = new List<string>();
            EndpointSnapshot immutable = new EndpointSnapshot(1, DateTime.UtcNow, false, devices, defaults, errors);
            devices.Clear(); defaults[0] = "changed"; errors.Add("later");
            Assert(immutable.Endpoints.Count == 1 && immutable.DefaultIds[0] == "id" && immutable.Errors.Count == 0, "snapshot copies input collections");
            bool readOnly = false;
            try { ((IList<EndpointInfo>)immutable.Endpoints).Clear(); } catch (NotSupportedException) { readOnly = true; }
            Assert(readOnly, "snapshot collections are immutable");
            bool duplicate = false;
            try { new EndpointSnapshot(0, DateTime.UtcNow, false, new EndpointInfo[] { immutable.Endpoints[0], immutable.Endpoints[0] }, new string[3], new string[0]); }
            catch (ArgumentException) { duplicate = true; }
            Assert(duplicate, "duplicate opaque IDs rejected");

            FakeState state = new FakeState();
            EndpointManager manager = new EndpointManager(delegate { return new FakeSource(state); }, 50);
            try
            {
                manager.WaitForInitial(5000);
                Assert(manager.Snapshot.Endpoints.Count == 1 && !manager.Snapshot.IsStale, "initial snapshot");
                EndpointSnapshot held = manager.Snapshot;
                state.Change(Sample("renamed", 8, true));
                Eventually(delegate { return manager.Snapshot.Endpoints[0].State == 8; }, "state/property change observed");
                Assert(held.Endpoints[0].Name == "A" && held.Endpoints[0].State == 1, "held snapshot unchanged after publication");
                state.Change(Sample("unused", 0, false));
                Eventually(delegate { return manager.Snapshot.Endpoints.Count == 0; }, "device removed");
                Assert(manager.Snapshot.DefaultIds[0] == null, "null default tracked");
                state.Change(Sample("reconnected", 1, true));
                Eventually(delegate { return manager.Snapshot.Endpoints.Count == 1 && manager.Snapshot.Endpoints[0].Name == "reconnected"; }, "device re-added");
                Volatile.Write(ref state.FailRead, 1);
                state.Notify();
                Eventually(delegate { return manager.Snapshot.IsStale; }, "failure published as stale");
                Assert(manager.Snapshot.Endpoints.Count == 1 && manager.Snapshot.Errors[0].Contains("Injected"), "failure retains last-known data and reason");
                Volatile.Write(ref state.FailRead, 0);
                Eventually(delegate { return !manager.Snapshot.IsStale && state.Starts >= 2; }, "failed source recreated and recovered");

                // A callback arriving DURING an enumeration must not be lost after that stale read returns.
                state.DuringRead = delegate { state.Change(Sample("during-read", 1, true)); };
                state.Notify();
                Eventually(delegate { return manager.Snapshot.Endpoints[0].Name == "during-read"; }, "notification during refresh retained");

                int inconsistencies = 0;
                Task reader = Task.Run(delegate
                {
                    for (int i = 0; i < 20000; i++)
                    {
                        EndpointSnapshot snapshot = manager.Snapshot;
                        if ((snapshot.Endpoints.Count == 0) != (snapshot.DefaultIds[0] == null)) Interlocked.Increment(ref inconsistencies);
                    }
                });
                Task[] writers = new Task[4];
                for (int t = 0; t < writers.Length; t++) writers[t] = Task.Run(delegate
                {
                    for (int i = 0; i < 1000; i++) state.Change(Sample("storm", 1, i % 2 == 0));
                });
                Task.WaitAll(writers); reader.Wait();
                state.Change(Sample("final", 1, true));
                Eventually(delegate { return manager.Snapshot.Endpoints.Count == 1 && manager.Snapshot.Endpoints[0].Name == "final"; }, "latest state after callback storm");
                Assert(inconsistencies == 0, "concurrent readers never see mixed snapshots/defaults");
                Assert(manager.NotificationCount >= 4000, "notification accounting");
                Assert(state.Owner != Thread.CurrentThread.ManagedThreadId && state.WrongThread == 0, "source operations stay on owning MTA thread");
                long version = manager.Snapshot.Version;
                long refreshes = manager.RefreshCount;
                Eventually(delegate { return manager.RefreshCount > refreshes; }, "periodic reconciliation");
                Assert(manager.Snapshot.Version == version, "unchanged content does not churn version");
            }
            finally { manager.Dispose(); }
            manager.Dispose();
            int readsAfterStop = state.Reads;
            state.Notify(); // Late/in-flight callback must be harmless after disposal.
            Assert(state.Reads == readsAfterStop && state.Starts == state.Disposes, "idempotent shutdown and every source disposed");
            Assert(manager.ShutdownError == null, "shutdown completed without cleanup error");

            FakeState initiallyBroken = new FakeState { FailRead = 1 };
            using (EndpointManager recovery = new EndpointManager(delegate { return new FakeSource(initiallyBroken); }, 50))
            {
                recovery.WaitForInitial(5000);
                Assert(recovery.Snapshot.IsStale && recovery.Snapshot.Endpoints.Count == 0, "initial failure is not empty success");
                Volatile.Write(ref initiallyBroken.FailRead, 0);
                Eventually(delegate { return !recovery.Snapshot.IsStale; }, "initial failure can recover");
            }
            Console.WriteLine("ENDPOINT MANAGER TEST PASS: " + checks + " assertions; immutable snapshots, role/state changes, recovery, callback races/storms, concurrent readers, owner-thread cleanup. Synthetic tests, not hardware evidence.");
            return checks;
        }
    }
}
