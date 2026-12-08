namespace DualWave.Core.Engine;

using DualWave.Core.Abstractions;

public sealed class OutputStateMachine
{
    private static readonly TimeSpan[] DefaultBackoff = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30)];
    private readonly TimeSpan[] _backoff;
    private int _attempt;

    public OutputStateMachine(TimeSpan[]? backoff = null) =>
        _backoff = backoff is { Length: > 0 } ? backoff : DefaultBackoff;

    public EndpointState State { get; private set; } = EndpointState.Unassigned;
    public DateTimeOffset? RetryAt { get; private set; }
    public void BeginOpen() { State = EndpointState.Opening; RetryAt = null; }
    public void Opened() { State = EndpointState.Running; _attempt = 0; RetryAt = null; }
    public void Fault(DateTimeOffset now) { State = EndpointState.Faulted; ScheduleReconnect(now); }
    public void ScheduleReconnect(DateTimeOffset now) { State = EndpointState.Reconnecting; RetryAt = now + _backoff[Math.Min(_attempt++, _backoff.Length - 1)]; }
    public bool ShouldRetry(DateTimeOffset now, bool active) => State == EndpointState.Reconnecting && active && RetryAt <= now;
    public void RetryNow() { if (State == EndpointState.Reconnecting) RetryAt = DateTimeOffset.MinValue; }
    public void Disable() { State = EndpointState.DisabledByUser; RetryAt = null; }
    public void Unassign() { State = EndpointState.Unassigned; RetryAt = null; }
}
