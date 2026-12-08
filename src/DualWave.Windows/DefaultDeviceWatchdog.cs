using DualWave.Core.Abstractions;
using DualWave.Core.Engine;
using DualWave.Windows.Wasapi;
using NAudio.CoreAudioApi;

namespace DualWave.Windows;

/// <summary>Debounces external default-device changes and rate-limits cable reassertion to five per minute.</summary>
public sealed class DefaultDeviceWatchdog : IDisposable
{
    private readonly string _cableId; private readonly bool _enabled; private readonly IDefaultDeviceService _defaults; private readonly ControlActor _actor; private readonly EndpointNotifications _notifications;
    private readonly Queue<long> _changes = new(); private readonly Timer _debounce; private int _disposed;
    public DefaultDeviceWatchdog(string cableId, bool enabled, IDefaultDeviceService defaults, ControlActor actor, EndpointNotifications notifications)
    {
        _cableId = cableId; _enabled = enabled; _defaults = defaults; _actor = actor; _notifications = notifications; _debounce = new Timer(_ => Reassert(), null, Timeout.Infinite, Timeout.Infinite);
        _notifications.DefaultDeviceChanged += OnDefaultChanged;
    }
    public event Action? Restored;
    private void OnDefaultChanged(DataFlow flow, Role role, string endpointId)
    {
        if (!_enabled || flow != DataFlow.Render || role is not (Role.Console or Role.Multimedia) || endpointId == _cableId) return;
        _debounce.Change(500, Timeout.Infinite);
    }
    private void Reassert()
    {
        _actor.Post(_ =>
        {
            var now = Environment.TickCount64; while (_changes.Count > 0 && now - _changes.Peek() >= 60_000) _changes.Dequeue();
            if (_changes.Count >= 5) return ValueTask.CompletedTask;
            if (_defaults.SetDefault(_cableId, out var ignoredError)) { _changes.Enqueue(now); Restored?.Invoke(); }
            return ValueTask.CompletedTask;
        });
    }
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return; _notifications.DefaultDeviceChanged -= OnDefaultChanged; _debounce.Dispose();
    }
}
