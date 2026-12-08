using System.Runtime.InteropServices;
using DualWave.Core.Abstractions;
using DualWave.Core.Engine;
using FluentAssertions;

namespace DualWave.Core.Tests;

public class RenderStrategyTests
{
    private static readonly AudioEndpoint Bluetooth = new("bt", "Croma", EndpointKind.Bluetooth, new AudioFormat(48_000, 2), true);

    [Fact]
    public void Chain_retries_invalidated_strategy_then_moves_on_and_disposes_every_failed_renderer()
    {
        var factory = new FakeFactory();
        factory.InvalidateAfterOneWrite.Add(RenderStrategy.WasapiOutEventProfile);
        factory.FailOnCreate.Add(RenderStrategy.WasapiOutEvent200);
        var attempts = new List<RenderAttempt>();
        var chain = new RenderStrategyChain(factory, retries: 3, retryWaitMs: 0, onAttempt: attempts.Add);

        var result = chain.Open(Bluetooth, cachedStrategy: null, latencyMs: 50, smokeTestSeconds: 1);
        try
        {
            result.Strategy.Should().Be(RenderStrategy.WasapiOutTimer200);
            attempts.Count(x => x.Strategy == RenderStrategy.WasapiOutEventProfile).Should().Be(3);
            attempts.Where(x => x.Strategy == RenderStrategy.WasapiOutEventProfile).Should().OnlyContain(x => x.HResult == 0x88890004);
            attempts.Count(x => x.Strategy == RenderStrategy.WasapiOutEvent200).Should().Be(1);
            attempts.Last().Success.Should().BeTrue();
            factory.Renderers.Where(x => x.Strategy == RenderStrategy.WasapiOutEventProfile).Should().OnlyContain(x => x.Disposed);
            factory.Renderers.Count(x => x.Strategy == RenderStrategy.WasapiOutTimer200).Should().Be(1);
        }
        finally { result.Renderer.Dispose(); }
    }

    [Fact]
    public void Cached_strategy_is_tried_first()
    {
        var factory = new FakeFactory();
        var attempts = new List<RenderAttempt>();
        var chain = new RenderStrategyChain(factory, retries: 1, retryWaitMs: 0, onAttempt: attempts.Add);

        var result = chain.Open(Bluetooth, cachedStrategy: (int)RenderStrategy.WasapiOutTimer200, latencyMs: 50, smokeTestSeconds: 0);
        try
        {
            result.Strategy.Should().Be(RenderStrategy.WasapiOutTimer200);
            attempts.Should().ContainSingle();
            attempts[0].Strategy.Should().Be(RenderStrategy.WasapiOutTimer200);
            factory.Renderers.Should().ContainSingle();
        }
        finally { result.Renderer.Dispose(); }
    }

    private sealed class FakeFactory : IRenderEndpointFactory
    {
        public List<FakeRenderer> Renderers { get; } = [];
        public HashSet<RenderStrategy> FailOnCreate { get; } = [];
        public HashSet<RenderStrategy> InvalidateAfterOneWrite { get; } = [];

        public IRenderEndpoint Create(AudioEndpoint endpoint, RenderStrategy strategy, int latencyMs)
        {
            if (FailOnCreate.Contains(strategy)) throw new InvalidOperationException("Synthetic create failure.");
            var renderer = new FakeRenderer(endpoint, strategy, InvalidateAfterOneWrite.Contains(strategy));
            Renderers.Add(renderer);
            return renderer;
        }
    }

    private sealed class FakeRenderer(AudioEndpoint endpoint, RenderStrategy strategy, bool invalidateOnFirstWrite) : IRenderEndpoint
    {
        private Exception? _fault;
        private bool _written;
        public AudioEndpoint Endpoint { get; } = endpoint;
        public RenderStrategy Strategy { get; } = strategy;
        public bool Disposed { get; private set; }
        public AudioFormat InputFormat => new(48_000, 2);
        public bool IsFaulted => _fault is not null;
        public Exception? Fault => _fault;

        public bool TryWrite(ReadOnlySpan<float> interleavedStereo, int frames, out int writtenFrames)
        {
            if (Disposed) throw new ObjectDisposedException(nameof(FakeRenderer));
            if (_fault is not null) { writtenFrames = 0; return false; }
            if (invalidateOnFirstWrite && !_written)
            {
                _written = true;
                _fault = new COMException("Synthetic device invalidated.", unchecked((int)RenderErrors.DeviceInvalidated));
                writtenFrames = 0;
                return false;
            }
            writtenFrames = frames;
            return true;
        }

        public void Dispose() => Disposed = true;
    }
}
