using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Application.Classification;

namespace ReviewAnalysis.Infrastructure.Classification;

/// <summary>Runs in the background for as long as the API does and classifies pending reviews.</summary>
public sealed class ClassificationWorker(
    IServiceScopeFactory scopeFactory,
    IClassificationSignal signal,
    TimeProvider timeProvider,
    ILogger<ClassificationWorker> logger) : BackgroundService
{
    private static readonly TimeSpan FallbackInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan FailureDelay = TimeSpan.FromMinutes(1);

    private bool _isRequeued;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (await TryProcessPendingAsync(stoppingToken))
            {
                await signal.WaitAsync(FallbackInterval, stoppingToken);
            }
            else
            {
                // Signals are ignored here; otherwise every import during an outage would retry at once.
                await Task.Delay(FailureDelay, timeProvider, stoppingToken);
            }
        }
    }

    private async Task<bool> TryProcessPendingAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (!_isRequeued)
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<RequeueReviewsHandler>().HandleAsync(cancellationToken);
                _isRequeued = true;
            }

            ClassificationOutcome outcome;
            do
            {
                outcome = await ClassifyBatchAsync(cancellationToken);
            }
            while (outcome == ClassificationOutcome.Classified);

            return outcome == ClassificationOutcome.NothingPending;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // For example the database is down. An exception that left this class would stop the whole API.
            logger.LogError(exception, "Classification worker failed and will try again");
            return false;
        }
    }

    private async Task<ClassificationOutcome> ClassifyBatchAsync(CancellationToken cancellationToken)
    {
        // The worker lives as long as the API, so each batch gets its own scope and therefore its own DbContext.
        await using var scope = scopeFactory.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ClassifyPendingReviewsHandler>().HandleAsync(cancellationToken);
    }
}
