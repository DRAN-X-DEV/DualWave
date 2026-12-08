using System.Threading.Channels;

namespace DualWave.Core.Engine;

public sealed class ControlActor : IAsyncDisposable
{
    private readonly Channel<Func<CancellationToken, ValueTask>> _commands = Channel.CreateUnbounded<Func<CancellationToken, ValueTask>>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _worker;
    public ControlActor() => _worker = Task.Run(RunAsync);
    public bool Post(Func<CancellationToken, ValueTask> command) => _commands.Writer.TryWrite(command);
    private async Task RunAsync()
    {
        try
        {
            await foreach (var command in _commands.Reader.ReadAllAsync(_stop.Token).ConfigureAwait(false))
                try { await command(_stop.Token).ConfigureAwait(false); } catch (OperationCanceledException) when (_stop.IsCancellationRequested) { break; }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
    }
    public async ValueTask DisposeAsync() { _commands.Writer.TryComplete(); _stop.Cancel(); try { await _worker.ConfigureAwait(false); } catch (OperationCanceledException) { } _stop.Dispose(); }
}
