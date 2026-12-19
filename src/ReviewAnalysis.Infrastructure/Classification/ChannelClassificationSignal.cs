using System.Threading.Channels;
using ReviewAnalysis.Application.Abstractions;

namespace ReviewAnalysis.Infrastructure.Classification;

public sealed class ChannelClassificationSignal(TimeProvider timeProvider) : IClassificationSignal
{
    // Room for one signal: while the worker is busy, any number of signals become a single wake-up.
    private readonly Channel<bool> _channel = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Notify() => _channel.Writer.TryWrite(true);

    public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var timeoutSource = new CancellationTokenSource(timeout, timeProvider);
        using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(timeoutSource.Token, cancellationToken);

        try
        {
            await _channel.Reader.ReadAsync(linkedSource.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Only the timeout passed, which is a normal way to wake up.
        }
    }
}
