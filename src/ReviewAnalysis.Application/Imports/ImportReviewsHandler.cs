using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Application.Imports;

public sealed class ImportReviewsHandler(
    IAppDbContext context,
    IClassificationSignal signal,
    ILogger<ImportReviewsHandler> logger)
{
    /// <summary>Returns null when the source does not know what was asked for.</summary>
    public async Task<ImportResult?> HandleAsync(IReviewSource source, CancellationToken cancellationToken)
    {
        if (await source.ReadAsync(cancellationToken) is not var (incomingReviews, unreadable))
        {
            return null;
        }

        var apps = await LoadAppsAsync(incomingReviews, cancellationToken);
        var knownReviewIds = await LoadKnownReviewIdsAsync(incomingReviews, cancellationToken);

        var added = 0;
        var skipped = 0;
        var invalid = unreadable;

        foreach (var incoming in incomingReviews)
        {
            if (!IsValid(incoming))
            {
                logger.LogWarning("Review {StoreReviewId} has unusable values and was not imported", incoming.StoreReviewId);
                invalid++;
                continue;
            }

            // Adding to the set also catches a review that appears twice in the same source.
            if (!knownReviewIds.Add(incoming.StoreReviewId))
            {
                skipped++;
                continue;
            }

            context.Reviews.Add(CreateReview(incoming, GetOrAddApp(incoming, apps)));
            added++;
        }

        await context.SaveChangesAsync(cancellationToken);
        signal.Notify();

        logger.LogInformation("Import finished: {Added} added, {Skipped} skipped, {Invalid} invalid", added, skipped, invalid);
        return new ImportResult(added, skipped, invalid);
    }

    private async Task<Dictionary<string, App>> LoadAppsAsync(
        IReadOnlyList<IncomingReview> incomingReviews, CancellationToken cancellationToken)
    {
        var storeAppIds = incomingReviews.Select(review => review.StoreAppId).Distinct().ToList();

        return await context.Apps
            .Where(app => storeAppIds.Contains(app.StoreAppId))
            .ToDictionaryAsync(app => app.StoreAppId, cancellationToken);
    }

    private async Task<HashSet<string>> LoadKnownReviewIdsAsync(
        IReadOnlyList<IncomingReview> incomingReviews, CancellationToken cancellationToken)
    {
        var storeReviewIds = incomingReviews.Select(review => review.StoreReviewId).ToList();

        return await context.Reviews
            .Where(review => storeReviewIds.Contains(review.StoreReviewId))
            .Select(review => review.StoreReviewId)
            .ToHashSetAsync(cancellationToken);
    }

    // Bad rows are expected in imported data, so they are counted here instead of letting the entities throw.
    private static bool IsValid(IncomingReview incoming) =>
        incoming.Rating is >= 1 and <= 5
        && !string.IsNullOrWhiteSpace(incoming.StoreAppId)
        && !string.IsNullOrWhiteSpace(incoming.AppName)
        && !string.IsNullOrWhiteSpace(incoming.StoreCategory)
        && !string.IsNullOrWhiteSpace(incoming.StoreReviewId)
        && !string.IsNullOrWhiteSpace(incoming.Content)
        && !string.IsNullOrWhiteSpace(incoming.Country);

    private static App GetOrAddApp(IncomingReview incoming, Dictionary<string, App> apps)
    {
        if (!apps.TryGetValue(incoming.StoreAppId, out var app))
        {
            app = new App(incoming.StoreAppId, incoming.AppName, incoming.StoreCategory);
            apps.Add(incoming.StoreAppId, app);
        }

        return app;
    }

    private static Review CreateReview(IncomingReview incoming, App app) =>
        new(
            app,
            incoming.StoreReviewId,
            incoming.Rating,
            incoming.Version,
            incoming.Title,
            incoming.Content,
            incoming.ReviewedAt,
            incoming.Country);
}
