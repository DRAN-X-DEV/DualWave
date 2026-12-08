namespace DualWave.Windows.Lifecycle;

/// <summary>
/// Owns the per-session mutex and a named auto-reset event used to bring an already-running
/// instance to the foreground. The listener runs on a background thread and never blocks WPF.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    public const string DefaultMutexName = "AuraLink.SingleInstance.v2";
    public const string DefaultActivateEventName = "AuraLink.Activate.v2";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _activate;
    private readonly Thread? _listener;
    private int _disposed;

    public SingleInstance(string mutexName = DefaultMutexName, string activateEventName = DefaultActivateEventName)
    {
        _mutex = new Mutex(initiallyOwned: true, mutexName, out var created);
        IsFirst = created;
        _activate = new EventWaitHandle(false, EventResetMode.AutoReset, activateEventName);
        if (!created) return;

        _listener = new Thread(Listen)
        {
            IsBackground = true,
            Name = "DualWave activation listener"
        };
        _listener.Start();
    }

    public bool IsFirst { get; }
    public event Action? ActivationRequested;

    /// <summary>Called by the second process after it loses the mutex.</summary>
    public void SignalFirstInstance()
    {
        try { _activate.Set(); }
        catch { }
    }

    private void Listen()
    {
        while (Volatile.Read(ref _disposed) == 0)
        {
            try
            {
                if (_activate.WaitOne(500)) ActivationRequested?.Invoke();
            }
            catch (ObjectDisposedException) { return; }
            catch { /* Activation is best-effort; never take the app down. */ }
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try { _activate.Set(); } catch { }
        try { _listener?.Join(750); } catch { }
        if (IsFirst)
        {
            try { _mutex.ReleaseMutex(); } catch { }
        }
        _activate.Dispose();
        _mutex.Dispose();
    }
}
