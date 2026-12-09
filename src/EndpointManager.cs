using System;
using System.Threading;
using System.Threading.Tasks;

namespace OmniAudio
{
    // One MTA owner for native enumeration and notifications; no RCWs escape this worker.
    internal sealed class EndpointManager : IDisposable
    {
        private readonly Func<IEndpointSource> factory;
        private readonly AutoResetEvent wake = new AutoResetEvent(false);
        private readonly TaskCompletionSource<bool> initial = new TaskCompletionSource<bool>();
        private readonly Thread worker;
        private readonly int reconciliationMs;
        private int stopping;
        private long notificationCount;
        private long refreshCount;
        private string shutdownError;
        private EndpointSnapshot current = new EndpointSnapshot(0, DateTime.MinValue, true,
            new EndpointInfo[0], new string[3], new string[] { "Initial enumeration pending" });

        internal EndpointManager() : this(delegate { return new WindowsEndpointSource(); }, 5000) { }
        internal EndpointManager(Func<IEndpointSource> factory, int reconciliationMs)
        {
            if (factory == null) throw new ArgumentNullException("factory");
            if (reconciliationMs < 10) throw new ArgumentOutOfRangeException("reconciliationMs");
            this.factory = factory; this.reconciliationMs = reconciliationMs;
            worker = new Thread(Run) { IsBackground = true, Name = "OmniAudio endpoint owner" };
            worker.SetApartmentState(ApartmentState.MTA);
            worker.Start();
        }
        internal EndpointSnapshot Snapshot { get { return Volatile.Read(ref current); } }
        internal long NotificationCount { get { return Interlocked.Read(ref notificationCount); } }
        internal long RefreshCount { get { return Interlocked.Read(ref refreshCount); } }
        internal string ShutdownError { get { return Volatile.Read(ref shutdownError); } }
        internal void WaitForInitial(int milliseconds)
        {
            if (!initial.Task.Wait(milliseconds)) throw new TimeoutException("Endpoint initialization timed out");
        }
        private void Signal()
        {
            if (Volatile.Read(ref stopping) != 0) return;
            Interlocked.Increment(ref notificationCount);
            try { wake.Set(); } catch (ObjectDisposedException) { }
        }
        private void Publish(EndpointSnapshot candidate)
        {
            EndpointSnapshot previous = Snapshot;
            long version = previous.SameContent(candidate) ? previous.Version : previous.Version + 1;
            // Even unchanged content gets a fresh observed timestamp after successful reconciliation.
            Interlocked.Exchange(ref current, candidate.AtVersion(version));
        }
        private void CloseSource(ref IEndpointSource source)
        {
            if (source == null) return;
            try { source.Dispose(); }
            catch (Exception ex) { Volatile.Write(ref shutdownError, ex.GetType().Name + ": " + ex.Message); }
            finally { source = null; }
        }
        private void Run()
        {
            IEndpointSource source = null;
            try
            {
                while (Volatile.Read(ref stopping) == 0)
                {
                    try
                    {
                        if (source == null)
                        {
                            source = factory();
                            source.Start(Signal); // Register before first enumeration to close the startup race.
                        }
                        Interlocked.Increment(ref refreshCount);
                        Publish(source.Read());
                    }
                    catch (Exception ex)
                    {
                        Publish(Snapshot.Failed(ex.GetType().Name + ": " + ex.Message));
                        CloseSource(ref source); // Recreate stale native enumerators on the next bounded retry.
                    }
                    finally { initial.TrySetResult(true); }
                    if (Volatile.Read(ref stopping) != 0) break;
                    // Auto-reset signal coalesces callback storms in bounded memory. Periodic reconciliation
                    // covers missed notifications; failed reads retry after at most one second.
                    wake.WaitOne(Snapshot.IsStale ? Math.Min(1000, reconciliationMs) : reconciliationMs);
                }
            }
            finally
            {
                CloseSource(ref source);
                initial.TrySetResult(true);
                wake.Dispose();
            }
        }
        public void Dispose()
        {
            Interlocked.Exchange(ref stopping, 1);
            try { wake.Set(); } catch (ObjectDisposedException) { }
            if (!worker.Join(5000)) throw new TimeoutException("Endpoint worker is blocked in a native call; shutdown requested but cleanup not confirmed");
        }
    }
}
