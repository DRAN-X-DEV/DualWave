using DualWave.Core.Abstractions;

namespace DualWave.Core.Engine;

/// <summary>Open strategies in the order required by the v2 change order.</summary>
public enum RenderStrategy
{
    WasapiOutEventProfile = 1,
    WasapiOutEvent200 = 2,
    WasapiOutTimer200 = 3,
    WasapiOutAutoConvert48k = 4,
    WaveOutEvent = 5
}

public sealed record RenderAttempt(RenderStrategy Strategy, int Attempt, bool Success, uint? HResult, string Step, string Message);

public sealed record RenderOpenResult(IRenderEndpoint Renderer, RenderStrategy Strategy, IReadOnlyList<RenderAttempt> Attempts);

public interface IRenderEndpointFactory
{
    IRenderEndpoint Create(AudioEndpoint endpoint, RenderStrategy strategy, int latencyMs);
}

public static class RenderErrors
{
    public const uint DeviceInvalidated = 0x88890004;
    public const uint ServiceNotRunning = 0x88890026;

    public static bool IsInvalidated(Exception? exception)
    {
        if (exception is null) return false;
        if (exception is AggregateException aggregate) return aggregate.InnerExceptions.Any(IsInvalidated);
        var hresult = (uint)exception.HResult;
        if (hresult is DeviceInvalidated or ServiceNotRunning) return true;
        return IsInvalidated(exception.InnerException);
    }

    public static uint? HResultOf(Exception? exception)
    {
        if (exception is null) return null;
        if (exception is AggregateException aggregate)
            return aggregate.InnerExceptions.Select(HResultOf).FirstOrDefault(x => x is not null);
        var inner = HResultOf(exception.InnerException);
        if (inner is not null) return inner;
        return exception.HResult != 0 ? (uint)exception.HResult : null;
    }
}

public sealed class RenderOpenException : Exception
{
    public RenderOpenException(string step, string message, Exception? inner = null, IReadOnlyList<RenderAttempt>? attempts = null)
        : base(message, inner)
    {
        Step = step;
        Attempts = attempts ?? [];
    }
    public string Step { get; }
    public IReadOnlyList<RenderAttempt> Attempts { get; }
}

/// <summary>
/// Tries S1..S5 per endpoint. A device-invalidated HRESULT disposes the renderer, re-fetches
/// the device through the factory, waits, and retries the same strategy before moving on.
/// </summary>
public sealed class RenderStrategyChain
{
    private static readonly RenderStrategy[] AllStrategies =
    [
        RenderStrategy.WasapiOutEventProfile,
        RenderStrategy.WasapiOutEvent200,
        RenderStrategy.WasapiOutTimer200,
        RenderStrategy.WasapiOutAutoConvert48k,
        RenderStrategy.WaveOutEvent
    ];

    private readonly IRenderEndpointFactory _factory;
    private readonly int _retries;
    private readonly int _retryWaitMs;
    private readonly Action<RenderAttempt>? _onAttempt;

    public RenderStrategyChain(IRenderEndpointFactory factory, int retries = 3, int retryWaitMs = 1000, Action<RenderAttempt>? onAttempt = null)
    {
        _factory = factory;
        _retries = Math.Max(1, retries);
        _retryWaitMs = Math.Max(0, retryWaitMs);
        _onAttempt = onAttempt;
    }

    public RenderOpenResult Open(AudioEndpoint endpoint, int? cachedStrategy = null, int latencyMs = 50, int smokeTestSeconds = 2, RenderStrategy? only = null)
    {
        var attempts = new List<RenderAttempt>();
        foreach (var strategy in Order(cachedStrategy, only))
        {
            for (var attempt = 1; attempt <= _retries; attempt++)
            {
                IRenderEndpoint? renderer = null;
                try
                {
                    var strategyLatency = strategy == RenderStrategy.WasapiOutEventProfile ? Math.Max(20, latencyMs) : 200;
                    renderer = _factory.Create(endpoint, strategy, strategyLatency) ?? throw new RenderOpenException("create", "Renderer factory returned null.");
                    Smoke(renderer, smokeTestSeconds);
                    renderer.Flush();
                    var success = new RenderAttempt(strategy, attempt, true, null, "smoke", "opened");
                    attempts.Add(success); Notify(success);
                    return new RenderOpenResult(renderer, strategy, attempts);
                }
                catch (Exception ex)
                {
                    SafeDispose(renderer);
                    var failed = new RenderAttempt(strategy, attempt, false, RenderErrors.HResultOf(ex), ex is RenderOpenException open ? open.Step : "open", ex.Message);
                    attempts.Add(failed); Notify(failed);
                    if (RenderErrors.IsInvalidated(ex) && attempt < _retries)
                    {
                        if (_retryWaitMs > 0) Thread.Sleep(_retryWaitMs);
                        continue;
                    }
                    break;
                }
            }
        }
        throw new RenderOpenException("chain", $"No render strategy could open {endpoint.Name}.", null, attempts);
    }

    private static IEnumerable<RenderStrategy> Order(int? cachedStrategy, RenderStrategy? only)
    {
        if (only is not null) return [only.Value];
        if (cachedStrategy is null || !Enum.IsDefined((RenderStrategy)cachedStrategy.Value)) return AllStrategies;
        var cached = (RenderStrategy)cachedStrategy.Value;
        return [cached, .. AllStrategies.Where(strategy => strategy != cached)];
    }

    private static void Smoke(IRenderEndpoint renderer, int seconds)
    {
        if (renderer.IsFaulted) throw Fault(renderer);
        if (seconds <= 0) return;
        var rate = renderer.InputFormat.SampleRate > 0 ? renderer.InputFormat.SampleRate : 48_000;
        var frames = Math.Max(1, rate / 100);
        var silence = new float[frames * 2];
        var deadline = Environment.TickCount64 + seconds * 1000L;
        while (Environment.TickCount64 < deadline)
        {
            if (renderer.IsFaulted) throw Fault(renderer);
            renderer.TryWrite(silence, frames, out _);
            Thread.Sleep(5);
        }
        if (renderer.IsFaulted) throw Fault(renderer);
    }

    private static RenderOpenException Fault(IRenderEndpoint renderer) =>
        new("smoke", renderer.Fault?.Message ?? "Renderer faulted during the silent smoke test.", renderer.Fault);

    private static void SafeDispose(IRenderEndpoint? renderer)
    {
        try { renderer?.Dispose(); } catch (Exception) { }
    }

    private void Notify(RenderAttempt attempt)
    {
        try { _onAttempt?.Invoke(attempt); } catch (Exception) { }
    }
}
