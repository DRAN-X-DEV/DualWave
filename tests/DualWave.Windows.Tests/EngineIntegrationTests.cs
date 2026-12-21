using System.Diagnostics;
using DualWave.Core.Abstractions;
using DualWave.Core.Engine;
using DualWave.Windows.Wasapi;
using FluentAssertions;

namespace DualWave.Windows.Tests;

public class EngineIntegrationTests
{
    private static readonly AudioEndpoint Cable = Endpoint("cable", EndpointKind.VirtualCable);
    private static readonly AudioEndpoint Laptop = Endpoint("laptop", EndpointKind.LaptopSpeaker);
    private static readonly AudioEndpoint Bluetooth = Endpoint("bluetooth", EndpointKind.Bluetooth);

    private static AudioEndpoint Endpoint(string id, EndpointKind kind) =>
        new(id, id, kind, new AudioFormat(48_000, 2), true);

    [Fact]
    public async Task Bluetooth_fault_remaps_laptop_then_reconnects_and_restores_roles()
    {
        var factory = new FakeFactory();
        var routing = new RoutingConfig("CinemaSurround", 100, false,
            new OutputRoutingConfig(Role: OutputRoles.Front, MeasuredLatencyMs: 40),
            new OutputRoutingConfig(Role: OutputRoles.SurroundBass, MeasuredLatencyMs: 300),
            DefaultFrontDelayMs: 150, AutoRemap: true, LoopbackFollowsEndpointVolume: true);
        using var engine = new WindowsAudioEngine(Cable, [Laptop, Bluetooth], routing,
            rendererFactory: factory, smokeTestSeconds: 0, openRetries: 1, retryWaitMs: 0,
            capture: new FakeCapture(), keepAlive: new NoopDisposable(),
            reconnectBackoff: [TimeSpan.FromMilliseconds(500)], enableNotifications: false);
        var reconnectEvents = new System.Collections.Concurrent.ConcurrentQueue<int>();
        engine.OutputReconnected += reconnectEvents.Enqueue;
        engine.Start();

        await WaitUntil(() => engine.GetDiagnostics().All(x => x.State == "Running"), 2000);
        engine.CurrentPlan.Laptop!.Role.Should().Be(OutputRoles.Front);
        engine.CurrentPlan.Bluetooth!.Role.Should().Be(OutputRoles.SurroundBass);
        engine.CurrentPlan.Laptop.DelayMs.Should().Be(260);
        reconnectEvents.Should().BeEmpty("initial endpoint opens are not reconnects");

        var laptopRenderer = factory.For(Laptop.Id).Single();
        var bluetoothRenderer = factory.For(Bluetooth.Id).Single();
        bluetoothRenderer.Fail();

        await WaitUntil(() => engine.CurrentPlan.Laptop!.Role == OutputRoles.Everything && engine.CurrentPlan.Laptop.DelayMs == 0, 400);
        engine.GetDiagnostics()[1].State.Should().Be("Reconnecting");
        var framesBefore = laptopRenderer.FramesWritten;
        await Task.Delay(150);
        laptopRenderer.FramesWritten.Should().BeGreaterThan(framesBefore, "the laptop stream must stay continuous while Bluetooth is gone");

        await WaitUntil(() => engine.GetDiagnostics()[1].State == "Running", 3000);
        engine.CurrentPlan.Laptop!.Role.Should().Be(OutputRoles.Front);
        engine.CurrentPlan.Bluetooth!.Role.Should().Be(OutputRoles.SurroundBass);
        engine.CurrentPlan.Laptop.DelayMs.Should().Be(260, "the saved acoustic measurement must be reapplied after reconnect");
        reconnectEvents.Should().ContainSingle().Which.Should().Be(1);
        engine.Reconnects[1].Should().Be(1);
        factory.For(Bluetooth.Id).Should().HaveCount(2);
        var reconnectedRenderer = factory.For(Bluetooth.Id).Last();
        await WaitUntil(() => reconnectedRenderer.FramesWritten > 0, 1000);
    }

    [Fact]
    public async Task Missing_bluetooth_starts_laptop_only_and_keeps_the_laptop_running()
    {
        var factory = new FakeFactory { FailEndpoints = { Bluetooth.Id } };
        var routing = new RoutingConfig("CinemaSurround", 100, false,
            new OutputRoutingConfig(OutputRoles.Front), new OutputRoutingConfig(OutputRoles.SurroundBass),
            DefaultFrontDelayMs: 150, AutoRemap: true, LoopbackFollowsEndpointVolume: true);
        using var engine = new WindowsAudioEngine(Cable, [Laptop, Bluetooth], routing,
            rendererFactory: factory, smokeTestSeconds: 0, openRetries: 1, retryWaitMs: 0,
            capture: new FakeCapture(), keepAlive: new NoopDisposable(),
            reconnectBackoff: [TimeSpan.FromMilliseconds(200)], enableNotifications: false);
        engine.Start();

        engine.CurrentPlan.Laptop!.Role.Should().Be(OutputRoles.Everything);
        engine.CurrentPlan.Laptop.DelayMs.Should().Be(0);
        engine.GetDiagnostics()[0].State.Should().Be("Running");
        engine.GetDiagnostics()[1].State.Should().Be("Reconnecting");
        var laptopRenderer = factory.For(Laptop.Id).Single();
        await WaitUntil(() => laptopRenderer.FramesWritten > 0, 1000);
    }

    [Fact]
    public void Cable_volume_control_updates_the_published_plan()
    {
        var routing = new RoutingConfig("Standard", 80, false,
            new OutputRoutingConfig(OutputRoles.Everything), new OutputRoutingConfig(OutputRoles.Everything),
            LoopbackFollowsEndpointVolume: true);
        using var engine = new WindowsAudioEngine(Cable, [Laptop, Bluetooth], routing,
            rendererFactory: new FakeFactory(), smokeTestSeconds: 0, openRetries: 1, retryWaitMs: 0,
            capture: new FakeCapture(), keepAlive: new NoopDisposable(), enableNotifications: false);

        engine.SetCaptureVolume(.5f, false);
        engine.CurrentPlan.InputGain.Should().BeApproximately(.5, 1e-9);
        engine.CurrentPlan.MasterVolumePct.Should().Be(100);

        engine.SetCaptureVolume(.5f, true);
        engine.CurrentPlan.InputGain.Should().Be(0);
    }

    [Fact]
    public void Acoustic_calibration_is_rejected_when_an_output_is_a_silent_sink()
    {
        var factory = new FakeFactory { SilentEndpoints = { Bluetooth.Id } };
        using var engine = new WindowsAudioEngine(Cable, [Laptop, Bluetooth],
            rendererFactory: factory, smokeTestSeconds: 0, openRetries: 1, retryWaitMs: 0,
            capture: new FakeCapture(), keepAlive: new NoopDisposable(), enableNotifications: false);

        engine.BothRunning.Should().BeTrue();
        engine.SupportsAcousticCalibration.Should().BeFalse();
        var act = () => engine.BeginCalibration(new float[480], new float[480]);
        act.Should().Throw<InvalidOperationException>().WithMessage("Calibration requires active physical renderers for both outputs.");
    }

    [Fact]
    public async Task Invalidated_capture_stops_reading_the_closed_stream()
    {
        var capture = new InvalidatedCapture();
        using var engine = new WindowsAudioEngine(Cable, [Laptop, Bluetooth],
            rendererFactory: new FakeFactory(), smokeTestSeconds: 0, openRetries: 1, retryWaitMs: 0,
            capture: capture, enableNotifications: false);
        engine.Start();

        await WaitUntil(() => engine.CaptureInvalidated, 2000);
        capture.Reads.Should().Be(1);
    }

    [Fact]
    public async Task Disposal_waits_to_release_capture_resources_until_a_stalled_read_returns()
    {
        var capture = new StalledCapture();
        using var engine = new WindowsAudioEngine(Cable, [Laptop, Bluetooth],
            rendererFactory: new FakeFactory(), smokeTestSeconds: 0, openRetries: 1, retryWaitMs: 0,
            capture: capture, enableNotifications: false);
        engine.Start();

        try
        {
            capture.Entered.Wait(TimeSpan.FromSeconds(2)).Should().BeTrue();
            await Task.Run(engine.Dispose).WaitAsync(TimeSpan.FromSeconds(5));
            capture.Released.Should().BeFalse();
        }
        finally
        {
            capture.Unblock.Set();
        }

        await WaitUntil(() => capture.Released, 2000);
        capture.Entered.Dispose();
        capture.Unblock.Dispose();
    }

    private sealed class StalledCapture : IAudioCaptureSource
    {
        public AudioFormat Format { get; } = new(48_000, 2);
        public ManualResetEventSlim Entered { get; } = new();
        public ManualResetEventSlim Unblock { get; } = new();
        private int _released;
        public bool Released => Volatile.Read(ref _released) != 0;

        public bool TryRead(Span<float> interleavedStereo, out int frames, out bool silent)
        {
            Entered.Set();
            Unblock.Wait();
            frames = 0;
            silent = true;
            return false;
        }

        public void Dispose() => Volatile.Write(ref _released, 1);
    }

    private sealed class InvalidatedCapture : IAudioCaptureSource
    {
        public AudioFormat Format { get; } = new(48_000, 2);
        public int Reads { get; private set; }

        public bool TryRead(Span<float> interleavedStereo, out int frames, out bool silent)
        {
            Reads++;
            throw new System.Runtime.InteropServices.COMException("Capture endpoint invalidated", unchecked((int)0x88890004));
        }

        public void Dispose() { }
    }

    private static async Task WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            if (watch.ElapsedMilliseconds > timeoutMs) throw new TimeoutException("Condition was not met in time.");
            await Task.Delay(10);
        }
    }

    private sealed class NoopDisposable : IDisposable { public void Dispose() { } }

    private sealed class FakeCapture : IAudioCaptureSource
    {
        private float _value;
        public AudioFormat Format { get; } = new(48_000, 2);
        public bool TryRead(Span<float> interleavedStereo, out int frames, out bool silent)
        {
            frames = Math.Min(interleavedStereo.Length / 2, 480);
            silent = false;
            for (var i = 0; i < frames * 2; i++) { interleavedStereo[i] = _value; _value += .0001f; if (_value > .5f) _value = 0; }
            Thread.Sleep(5);
            return true;
        }
        public void Dispose() { }
    }

    private sealed class FakeFactory : IRenderEndpointFactory
    {
        private readonly Dictionary<string, List<FakeRenderer>> _renderers = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> FailEndpoints { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> SilentEndpoints { get; } = new(StringComparer.OrdinalIgnoreCase);

        public IRenderEndpoint Create(AudioEndpoint endpoint, RenderStrategy strategy, int latencyMs)
        {
            if (FailEndpoints.Contains(endpoint.Id)) throw new InvalidOperationException("Synthetic endpoint unavailable.");
            var renderer = new FakeRenderer(endpoint, strategy, SilentEndpoints.Contains(endpoint.Id));
            if (!_renderers.TryGetValue(endpoint.Id, out var list)) _renderers[endpoint.Id] = list = [];
            list.Add(renderer);
            return renderer;
        }

        public IReadOnlyList<FakeRenderer> For(string endpointId) =>
            _renderers.TryGetValue(endpointId, out var list) ? list : [];
    }

    private sealed class FakeRenderer(AudioEndpoint endpoint, RenderStrategy strategy, bool silentSink) : IRenderEndpoint
    {
        private volatile bool _failed;
        private long _frames;
        public AudioEndpoint Endpoint { get; } = endpoint;
        public RenderStrategy Strategy { get; } = strategy;
        public AudioFormat InputFormat => new(48_000, 2);
        public bool IsFaulted => _failed;
        public bool IsSilentSink => silentSink;
        public Exception? Fault => _failed ? new InvalidOperationException("Synthetic fault.") : null;
        public long FramesWritten => Interlocked.Read(ref _frames);

        public bool TryWrite(ReadOnlySpan<float> interleavedStereo, int frames, out int writtenFrames)
        {
            if (_failed) { writtenFrames = 0; return false; }
            Interlocked.Add(ref _frames, frames);
            writtenFrames = frames;
            return true;
        }

        public void Fail() => _failed = true;
        public void Dispose() { }
    }
}
