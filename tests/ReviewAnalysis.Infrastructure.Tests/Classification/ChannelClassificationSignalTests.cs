using Microsoft.Extensions.Time.Testing;
using ReviewAnalysis.Infrastructure.Classification;

namespace ReviewAnalysis.Infrastructure.Tests.Classification;

public class ChannelClassificationSignalTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(1);

    private readonly FakeTimeProvider _time = new();
    private readonly ChannelClassificationSignal _signal;

    public ChannelClassificationSignalTests() => _signal = new ChannelClassificationSignal(_time);

    [Fact]
    public async Task Repeated_signals_cause_a_single_wake_up()
    {
        _signal.Notify();
        _signal.Notify();
        _signal.Notify();

        await _signal.WaitAsync(Timeout, CancellationToken.None);

        Assert.False(_signal.WaitAsync(Timeout, CancellationToken.None).IsCompleted);
    }

    [Fact]
    public async Task Wait_ends_normally_when_the_timeout_passes()
    {
        var wait = _signal.WaitAsync(Timeout, CancellationToken.None);
        Assert.False(wait.IsCompleted);

        _time.Advance(Timeout);

        await wait.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Wait_is_cancelled_when_the_application_stops()
    {
        using var stopping = new CancellationTokenSource();
        var wait = _signal.WaitAsync(Timeout, stopping.Token);

        await stopping.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
    }
}
