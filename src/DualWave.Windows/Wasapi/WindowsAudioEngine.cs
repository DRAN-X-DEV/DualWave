using System.Runtime.InteropServices;
using DualWave.Core.Abstractions;
using DualWave.Core.Buffers;
using DualWave.Core.Engine;
using DualWave.Core.Resampling;
using DualWave.Core.Sync;
using DualWave.Windows.Lifecycle;
using NAudio.CoreAudioApi;

namespace DualWave.Windows.Wasapi;

/// <summary>
/// Real-device two-output router. Each path has its own render thread, drift controller and
/// reconnect state machine; a Bluetooth fault never stalls the laptop path.
/// </summary>
public sealed class WindowsAudioEngine : IDisposable
{
    private readonly IAudioCaptureSource _capture;
    private readonly IDisposable? _keepAlive;
    private readonly AudioEndpoint[] _outputs;
    private readonly Path?[] _paths = new Path?[2];
    private readonly OutputStateMachine[] _states;
    private readonly AudioEngine _router;
    private readonly float[] _captureBuffer;
    private readonly int _blockFrames;
    private readonly int _blockMs;
    private readonly AudioLogRing _audioLog;
    private readonly CancellationTokenSource _stop = new();
    private readonly Thread _captureThread;
    private readonly Thread _controlThread;
    private readonly RenderStrategyChain _chain;
    private readonly int?[] _cachedStrategies;
    private readonly int _latencyMs;
    private readonly int _smokeTestSeconds;
    private readonly Action<int, int>? _onStrategy;
    private readonly EndpointNotifications? _notifications;
    private readonly int[] _retryNow = new int[2];
    private readonly int[] _reconnects = new int[2];
    private readonly string?[] _lastErrors = new string?[2];
    private RoutingConfig _routing;
    private double _captureScalar = 1;
    private bool _captureMuted;
    private bool _started;
    private int _disposed;
    private long _captureGaps;
    private int _captureInvalidated;

    public WindowsAudioEngine(
        AudioEndpoint cable,
        IReadOnlyList<AudioEndpoint> outputs,
        RoutingConfig? routing = null,
        AudioLogRing? audioLog = null,
        IRenderEndpointFactory? rendererFactory = null,
        IReadOnlyList<int?>? cachedStrategies = null,
        int latencyMs = 50,
        int smokeTestSeconds = 2,
        int openRetries = 3,
        int retryWaitMs = 1000,
        Action<RenderAttempt>? onAttempt = null,
        Action<int, int>? onStrategy = null,
        IAudioCaptureSource? capture = null,
        IDisposable? keepAlive = null,
        TimeSpan[]? reconnectBackoff = null,
        bool enableNotifications = true)
    {
        if (outputs.Count != 2) throw new ArgumentException("Two render endpoints are required: laptop and Bluetooth.", nameof(outputs));
        if (outputs.Any(x => x.Id == cable.Id)) throw new ArgumentException("The capture cable cannot be selected as an audible output.", nameof(outputs));
        _outputs = outputs.ToArray();
        _capture = capture ?? new WasapiLoopbackSource(cable.Id);
        _keepAlive = keepAlive ?? (capture is null ? new KeepAliveRenderer(cable) : null);
        _audioLog = audioLog ?? new AudioLogRing();
        _latencyMs = latencyMs;
        _smokeTestSeconds = Math.Max(0, smokeTestSeconds);
        _onStrategy = onStrategy;
        _routing = routing ?? new RoutingConfig();
        _cachedStrategies = new int?[2];
        if (cachedStrategies is not null)
            for (var i = 0; i < Math.Min(2, cachedStrategies.Count); i++) _cachedStrategies[i] = cachedStrategies[i];
        _states = [new OutputStateMachine(reconnectBackoff), new OutputStateMachine(reconnectBackoff)];

        var rate = _capture.Format.SampleRate;
        _blockFrames = Math.Max(1, rate / 100);
        _blockMs = Math.Max(1, _blockFrames * 1000 / rate);
        _router = new AudioEngine(rate, 4096);
        _captureBuffer = new float[4096 * 2];
        _chain = new RenderStrategyChain(rendererFactory ?? new WasapiOutRendererFactory(), openRetries, retryWaitMs, onAttempt);

        if (enableNotifications)
        {
            try
            {
                _notifications = new EndpointNotifications();
                _notifications.DeviceStateChanged += OnDeviceStateChanged;
            }
            catch (Exception) { _notifications = null; }
        }

        try
        {
            for (var i = 0; i < 2; i++) TryOpen(i, initial: true);
            if (Volatile.Read(ref _paths[0]) is null && Volatile.Read(ref _paths[1]) is null)
                throw new InvalidOperationException(
                    $"Neither output could be opened. Laptop: {_lastErrors[0] ?? "unknown"}; Bluetooth: {_lastErrors[1] ?? "unknown"}.");
        }
        catch
        {
            Dispose();
            throw;
        }

        PublishPlan();
        _captureThread = new Thread(CaptureLoop) { IsBackground = true, Name = "DualWave capture and Standard routing", Priority = ThreadPriority.Highest };
        _controlThread = new Thread(ControlLoop) { IsBackground = true, Name = "DualWave output control", Priority = ThreadPriority.AboveNormal };
    }

    public bool CaptureInvalidated => Volatile.Read(ref _captureInvalidated) != 0;
    public long CaptureGaps => Interlocked.Read(ref _captureGaps);
    public long CaptureDiscontinuities => (_capture as WasapiLoopbackSource)?.Discontinuities ?? 0;
    public IReadOnlyList<int> Strategies => [.. _paths.Select(path => path is null ? 0 : (int)path.Strategy)];
    public EngineParams CurrentPlan => _router.Parameters;
    public MeterBank Meters => _router.Meters;
    public IReadOnlyList<int> Reconnects => [.. _reconnects];
    public int SampleRate => _capture.Format.SampleRate;
    public bool BothRunning => Volatile.Read(ref _paths[0]) is not null && Volatile.Read(ref _paths[1]) is not null;
    public bool SupportsAcousticCalibration =>
        Volatile.Read(ref _paths[0]) is { Renderer.IsSilentSink: false } &&
        Volatile.Read(ref _paths[1]) is { Renderer.IsSilentSink: false };
    public bool IsCalibrating => _router.IsCalibrating;
    public long CalibrationStartedMs => _router.CalibrationStartedMs;
    public event Action<int>? OutputReconnected;

    public void BeginCalibration(float[] laptopBurst, float[] bluetoothBurst)
    {
        if (!SupportsAcousticCalibration)
            throw new InvalidOperationException("Calibration requires active physical renderers for both outputs.");
        for (var i = 0; i < 2; i++) Volatile.Read(ref _paths[i])?.BeginCalibration();
        _router.BeginCalibration(laptopBurst, bluetoothBurst);
    }

    public void EndCalibration()
    {
        _router.EndCalibration();
        for (var i = 0; i < 2; i++) Volatile.Read(ref _paths[i])?.EndCalibration();
    }

    /// <summary>
    /// 7.5 estimate: capture + DSP + FIFO + resampler + render buffer + Bluetooth radio, or the
    /// measured microphone total once calibration has stored it. Radio latency is assumed for Bluetooth.
    /// </summary>
    public double EstimateAvLagMs()
    {
        var routing = Volatile.Read(ref _routing);
        if (routing.MeasuredAvLagMs is > 0) return routing.MeasuredAvLagMs.Value;
        var laptop = routing.GetOutput(0);
        var bluetooth = routing.GetOutput(1);
        var measured = new List<double>(2);
        if (Volatile.Read(ref _paths[0]) is not null && laptop.MeasuredLatencyMs is > 0) measured.Add(laptop.MeasuredLatencyMs.Value);
        if (Volatile.Read(ref _paths[1]) is not null && bluetooth.MeasuredLatencyMs is > 0) measured.Add(bluetooth.MeasuredLatencyMs.Value);
        if (measured.Count > 0) return measured.Max();
        var captureMs = routing.LatencyProfileBufferMs;
        var dspMs = _router.LatencySamples * 1000.0 / _capture.Format.SampleRate;
        var fifoMs = routing.LatencyProfileBufferMs;
        var resamplerMs = 64.0 / 2 / _capture.Format.SampleRate * 1000;
        var renderMs = _latencyMs;
        var laptopRunning = Volatile.Read(ref _paths[0]) is not null;
        var bluetoothRunning = Volatile.Read(ref _paths[1]) is not null;
        var laptopTotal = captureMs + dspMs + fifoMs + resamplerMs + renderMs;
        var bluetoothTotal = laptopTotal + routing.AssumedBluetoothLatencyMs;
        return Math.Max(laptopRunning ? laptopTotal : 0, bluetoothRunning ? bluetoothTotal : 0);
    }

    public AudioPathDiagnostics[] GetDiagnostics()
    {
        var result = new AudioPathDiagnostics[2];
        for (var i = 0; i < 2; i++)
        {
            var path = Volatile.Read(ref _paths[i]);
            result[i] = path is null
                ? new AudioPathDiagnostics(_outputs[i].Name, 0, 0, 0, 0, 0, _states[i].State.ToString(), _reconnects[i], _lastErrors[i])
                : path.GetDiagnostics(_states[i].State.ToString(), _reconnects[i], _lastErrors[i]);
        }
        return result;
    }

    public void Publish(EngineParams parameters) => _router.Publish(parameters);

    public void UpdateRouting(RoutingConfig routing)
    {
        Volatile.Write(ref _routing, routing);
        PublishPlan();
    }

    /// <summary>Endpoint-volume compensation for the LoopbackFollowsEndpointVolume = false case.</summary>
    public void SetCaptureVolume(float scalar, bool muted)
    {
        var next = Math.Clamp(scalar, 0, 1);
        if (Math.Abs(next - Volatile.Read(ref _captureScalar)) < 1e-6 && muted == _captureMuted) return;
        Volatile.Write(ref _captureScalar, next);
        _captureMuted = muted;
        PublishPlan();
    }

    public void Start()
    {
        if (_started) return;
        _started = true;
        foreach (var path in _paths) path?.Start();
        _controlThread.Start();
        _captureThread.Start();
    }

    private void OnDeviceStateChanged(string deviceId, DeviceState state)
    {
        for (var i = 0; i < 2; i++)
            if (deviceId.Equals(_outputs[i].Id, StringComparison.OrdinalIgnoreCase) && state == DeviceState.Active)
                Interlocked.Exchange(ref _retryNow[i], 1);
    }

    private void ControlLoop()
    {
        using var mmcss = MmcssScope.Enter();
        while (!_stop.IsCancellationRequested)
        {
            var now = DateTimeOffset.UtcNow;
            for (var i = 0; i < 2; i++)
            {
                if (_stop.IsCancellationRequested) return;
                var path = Volatile.Read(ref _paths[i]);
                if (path is not null && path.IsDead)
                {
                    Volatile.Write(ref _paths[i], null);
                    _lastErrors[i] = path.Renderer.Fault?.Message ?? "Renderer stopped.";
                    path.Dispose();
                    _states[i].Fault(now);
                    _audioLog.TryWrite(new AudioLogEntry(Environment.TickCount64, 3, i, 0));
                    PublishPlan();
                }

                if (Interlocked.Exchange(ref _retryNow[i], 0) != 0) _states[i].RetryNow();
                if (Volatile.Read(ref _paths[i]) is null && _states[i].ShouldRetry(now, true)) TryOpen(i, initial: false);
            }
            Thread.Sleep(100);
        }
    }

    private bool TryOpen(int index, bool initial)
    {
        _states[index].BeginOpen();
        IRenderEndpoint? renderer = null;
        try
        {
            if (string.IsNullOrWhiteSpace(_outputs[index].Id))
                throw new RenderOpenException("open", "No endpoint is selected for this slot.");
            var result = _chain.Open(_outputs[index], _cachedStrategies[index], _latencyMs, _smokeTestSeconds);
            renderer = result.Renderer;
            if (_stop.IsCancellationRequested)
            {
                renderer.Dispose();
                return false;
            }
            var path = new Path(_outputs[index], renderer, result.Strategy, _capture.Format.SampleRate, _blockFrames, index, _audioLog);
            renderer = null;
            if (_started) path.Start();
            Volatile.Write(ref _paths[index], path);
            _cachedStrategies[index] = (int)result.Strategy;
            _states[index].Opened();
            _lastErrors[index] = null;
            if (!initial) Interlocked.Increment(ref _reconnects[index]);
            try { _onStrategy?.Invoke(index, (int)result.Strategy); } catch (Exception) { }
            PublishPlan();
            if (!initial)
            {
                try { OutputReconnected?.Invoke(index); } catch (Exception) { }
            }
            return true;
        }
        catch (Exception ex)
        {
            renderer?.Dispose();
            _lastErrors[index] = ex.Message;
            _states[index].Fault(DateTimeOffset.UtcNow);
            _audioLog.TryWrite(new AudioLogEntry(Environment.TickCount64, 4, index, 0));
            PublishPlan();
            return false;
        }
    }

    private void PublishPlan()
    {
        var routing = Volatile.Read(ref _routing);
        var laptopRunning = Volatile.Read(ref _paths[0]) is not null;
        var secondary = Volatile.Read(ref _paths[1]);
        var bluetoothRunning = secondary is not null;
        if (secondary?.Renderer.IsSilentSink == true && _outputs[1].Kind == EndpointKind.Bluetooth &&
            Volatile.Read(ref _paths[0]) is { } mirrored)
        {
            // The native endpoint already has a head start: budget the software
            // delay only after allowing for the mirrored pipeline's own latency.
            routing = routing with
            {
                DefaultFrontDelayMs = RoutingPlan.EstimateMirrorDelay(
                    routing.AssumedBluetoothLatencyMs, mirrored.TargetFillMs,
                    mirrored.Renderer is WasapiOutRenderer renderer ? renderer.EstimatedQueueMs : 0,
                    _latencyMs)
            };
        }
        _router.Publish(RoutingPlan.Compute(routing, laptopRunning, bluetoothRunning,
            Volatile.Read(ref _captureScalar), _captureMuted));
    }

    private void CaptureLoop()
    {
        using var mmcss = MmcssScope.Enter();
        var lastPacket = Environment.TickCount64;
        var gapReported = false;
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                if (!_capture.TryRead(_captureBuffer, out var frames, out var silent))
                {
                    if (_router.IsCalibrating)
                    {
                        Thread.Sleep(_blockMs);
                        ProcessCalibrationBlock();
                    }
                    else
                    {
                        if (Environment.TickCount64 - lastPacket > 50 && !gapReported)
                        {
                            gapReported = true;
                            Interlocked.Increment(ref _captureGaps);
                        }
                        // A loopback event can stay signalled while no packet is available.
                        // Yield briefly so an idle desktop does not spin a core.
                        Thread.Sleep(1);
                    }
                    continue;
                }
                if (frames <= 0)
                {
                    if (_router.IsCalibrating) ProcessCalibrationBlock();
                    else Thread.Sleep(1);
                    continue;
                }
                lastPacket = Environment.TickCount64;
                gapReported = false;
                var input = _captureBuffer.AsSpan(0, frames * 2);
                if (silent) input.Clear();
                _router.Process(input);
                for (var i = 0; i < 2; i++) Volatile.Read(ref _paths[i])?.Queue(_router.Outputs[i].AsSpan(0, frames * 2));
            }
            catch (COMException ex) when (ex.HResult == unchecked((int)RenderErrors.DeviceInvalidated))
            {
                _audioLog.TryWrite(new AudioLogEntry(Environment.TickCount64, 1, -1, 0));
                Volatile.Write(ref _captureInvalidated, 1);
                return;
            }
            catch
            {
                _audioLog.TryWrite(new AudioLogEntry(Environment.TickCount64, 1, -1, 0));
                Thread.Sleep(10);
            }
        }
    }

    private void ProcessCalibrationBlock()
    {
        var block = _captureBuffer.AsSpan(0, _blockFrames * 2);
        block.Clear();
        _router.Process(block);
        for (var i = 0; i < 2; i++) Volatile.Read(ref _paths[i])?.Queue(_router.Outputs[i].AsSpan(0, _blockFrames * 2));
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _stop.Cancel();
        if (_started)
            AudioWorkerShutdown.AfterExit(DisposeResources, _captureThread, _controlThread);
        else
            DisposeResources();
    }

    private void DisposeResources()
    {
        if (_notifications is not null)
        {
            _notifications.DeviceStateChanged -= OnDeviceStateChanged;
            _notifications.Dispose();
        }
        for (var i = 0; i < 2; i++) Interlocked.Exchange(ref _paths[i], null)?.Dispose();
        _capture.Dispose();
        _keepAlive?.Dispose();
        _stop.Dispose();
    }

    private sealed class Path : IDisposable
    {
        private readonly IRenderEndpoint _endpoint;
        private readonly JitterFifo _fifo;
        private readonly VariableRateResampler _resampler;
        private readonly DriftController _drift;
        private readonly float[] _input, _output;
        private readonly int _blockFrames;
        private readonly int _index;
        private readonly AudioLogRing _audioLog;
        private readonly Thread _thread;
        private readonly CancellationTokenSource _stop = new();
        private readonly float[] _primeSilence;
        private int _dead;
        private int _calibrationMode;
        private long _underruns, _resyncs;
        private long _droppedFrames, _missingFrames;
        private double _adjustment;
        private int _fadeRemaining;
        private readonly int _fadeLength;

        public Path(AudioEndpoint endpoint, IRenderEndpoint renderer, RenderStrategy strategy, int inputRate, int blockFrames, int index, AudioLogRing audioLog)
        {
            _index = index; _audioLog = audioLog; _blockFrames = blockFrames; _endpoint = renderer; Strategy = strategy;
            var outputRate = renderer.InputFormat.SampleRate;
            _fifo = new JitterFifo(inputRate);
            _input = new float[blockFrames * 2];
            _resampler = new VariableRateResampler(inputRate, outputRate);
            _output = new float[checked(_resampler.MaximumOutputFrames(blockFrames) * 2)];
            // Bluetooth runs on its own (often unstable) clock; give it more fill headroom so
            // clock drift does not drain the FIFO into an underrun. Laptop is more stable.
            _drift = new DriftController(endpoint.Kind == EndpointKind.Bluetooth ? 80 : 60);
            // Deeper prime silence gives the drift controller more headroom to absorb clock
            // drift spikes before the FIFO empties into an underrun.
            _primeSilence = new float[Math.Max(2, inputRate / 10 * 2)];
            _fifo.Write(_primeSilence);
            _fadeLength = Math.Max(1, outputRate / 5);
            _fadeRemaining = _fadeLength;
            _thread = new Thread(RenderLoop) { IsBackground = true, Name = "DualWave render " + endpoint.Name, Priority = ThreadPriority.Highest };
        }

        public RenderStrategy Strategy { get; }
        public IRenderEndpoint Renderer => _endpoint;
        public double TargetFillMs => _endpoint.Endpoint.Kind == EndpointKind.Bluetooth ? 80 : 60;
        public bool IsDead => Volatile.Read(ref _dead) != 0 || _endpoint.IsFaulted;

        // The native Windows output has no consumer clock or audio work to perform.
        public void Start()
        {
            if (!_endpoint.IsSilentSink) _thread.Start();
        }

        public void Queue(ReadOnlySpan<float> audio)
        {
            if (_endpoint.IsSilentSink) return;
            var dropped = audio.Length / 2 - _fifo.Write(audio, dropOldest: false);
            if (dropped > 0) Interlocked.Add(ref _droppedFrames, dropped);
        }

        /// <summary>Calibration bursts must not be discarded by the drift controller's hard resync.</summary>
        public void BeginCalibration()
        {
            Volatile.Write(ref _calibrationMode, 1);
            _fifo.Clear();
            _fifo.Write(_primeSilence);
            _drift.Reset();
            Volatile.Write(ref _adjustment, 0);
            _fadeRemaining = 0;
        }

        public void EndCalibration()
        {
            Volatile.Write(ref _calibrationMode, 0);
            _fifo.Clear();
            _fifo.Write(_primeSilence);
            _drift.Reset();
            Volatile.Write(ref _adjustment, 0);
            _fadeRemaining = _fadeLength;
        }

        private void RenderLoop()
        {
            using var mmcss = MmcssScope.Enter();
            var pending = 0;
            var offset = 0;
            var lastUpdate = Environment.TickCount64;
            var fadeAfterBlock = false;
            while (!_stop.IsCancellationRequested)
            {
                if (_endpoint.IsFaulted) { Volatile.Write(ref _dead, 1); _audioLog.TryWrite(new AudioLogEntry(Environment.TickCount64, 3, _index, 0)); break; }
                if (pending == 0)
                {
                    var samples = _fifo.Read(_input);
                    var availableFrames = samples;
                    fadeAfterBlock = availableFrames < _blockFrames;
                    if (fadeAfterBlock)
                    {
                        Interlocked.Increment(ref _underruns);
                        Interlocked.Add(ref _missingFrames, _blockFrames - availableFrames);
                        var ramp = Math.Min(availableFrames, Math.Max(1, _resampler.InputRate / 200));
                        for (var i = 0; i < ramp; i++)
                        {
                            var frame = availableFrames - ramp + i;
                            var gain = (ramp - 1 - i) / (float)ramp;
                            _input[frame * 2] *= gain;
                            _input[frame * 2 + 1] *= gain;
                        }
                        _input.AsSpan(availableFrames * 2).Clear();
                        availableFrames = _blockFrames;
                    }
                    pending = _resampler.Process(_input.AsSpan(0, availableFrames * 2), _output, Volatile.Read(ref _adjustment));
                    if (pending == 0) continue;
                    ApplyFadeIn(pending);
                    if (fadeAfterBlock) _fadeRemaining = _fadeLength;
                    offset = 0;
                }
                try
                {
                    if (!_endpoint.TryWrite(_output.AsSpan(offset * 2, (pending - offset) * 2), pending - offset, out var written)) { Thread.Sleep(1); continue; }
                    offset += written;
                    if (offset >= pending) { pending = 0; offset = 0; }
                }
                catch { _audioLog.TryWrite(new AudioLogEntry(Environment.TickCount64, 2, _index, 0)); Thread.Sleep(250); }
                var now = Environment.TickCount64;
                var elapsed = now - lastUpdate;
                if (elapsed >= 20)
                {
                    if (Volatile.Read(ref _calibrationMode) == 0)
                    {
                        _drift.Update(_fifo.FillFrames * 1000.0 / _resampler.InputRate, elapsed);
                        Volatile.Write(ref _adjustment, _drift.Adjustment);
                        if (_drift.NeedsResync)
                        {
                            _fifo.Clear(); _fifo.Write(_primeSilence); _drift.Reset();
                            Volatile.Write(ref _adjustment, 0); Interlocked.Increment(ref _resyncs);
                        }
                    }
                    lastUpdate = now;
                }
            }
        }

        private void ApplyFadeIn(int frames)
        {
            if (_fadeRemaining <= 0) return;
            for (var frame = 0; frame < frames && _fadeRemaining > 0; frame++)
            {
                var gain = 1f - (float)_fadeRemaining / _fadeLength;
                _output[frame * 2] *= gain;
                _output[frame * 2 + 1] *= gain;
                _fadeRemaining--;
            }
        }

        public AudioPathDiagnostics GetDiagnostics(string state, long reconnects, string? lastError) =>
            new(_endpoint.Endpoint.Name, _fifo.FillFrames * 1000.0 / _resampler.InputRate, Volatile.Read(ref _adjustment) * 1_000_000,
                Interlocked.Read(ref _underruns), Interlocked.Read(ref _resyncs), (int)Strategy, state, reconnects, lastError,
                Interlocked.Read(ref _droppedFrames), Interlocked.Read(ref _missingFrames),
                _endpoint is WasapiOutRenderer renderer ? renderer.Underruns : 0,
                _resampler.BaseRatio * (1 + Volatile.Read(ref _adjustment)));

        public void Dispose()
        {
            _stop.Cancel();
            AudioWorkerShutdown.AfterExit(() =>
            {
                _endpoint.Dispose();
                _stop.Dispose();
            }, _thread);
        }
    }
}

public sealed record AudioPathDiagnostics(string Endpoint, double FifoFillMs, double DriftPpm, long Xruns, long Resyncs, int Strategy,
    string State = "Running", long Reconnects = 0, string? LastError = null,
    long DroppedFrames = 0, long MissingFrames = 0, long RendererUnderruns = 0, double ResamplingRatio = 1);
