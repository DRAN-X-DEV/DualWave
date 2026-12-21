using System.Diagnostics;

namespace DualWave.Windows.Wasapi;

internal static class AudioWorkerShutdown
{
    public static void AfterExit(Action cleanup, params Thread[] workers)
    {
        foreach (var worker in workers)
        {
            if (!worker.IsAlive || (worker != Thread.CurrentThread && worker.Join(TimeSpan.FromSeconds(2))))
                continue;

            // A native call may outlive cancellation. Keep its resources alive until it returns.
            var reaper = new Thread(() =>
            {
                foreach (var pending in workers)
                    if (pending.IsAlive) pending.Join();

                try { cleanup(); }
                catch (Exception) { Trace.TraceError("Deferred audio resource cleanup failed."); }
            })
            {
                IsBackground = true,
                Name = "DualWave deferred audio cleanup"
            };
            reaper.Start();
            return;
        }

        cleanup();
    }
}
