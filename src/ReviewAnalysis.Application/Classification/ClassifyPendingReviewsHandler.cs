using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Application.Classification;

/// <summary>Classifies one batch of pending reviews and stores the result.</summary>
public sealed class ClassifyPendingReviewsHandler(
    IAppDbContext context,
    ICategoryClassifier classifier,
    TimeProvider timeProvider,
    ILogger<ClassifyPendingReviewsHandler> logger)
{
    /// <summary>The most reviews sent in one request; fewer are processed without waiting for more.</summary>
    public const int BatchSize = 16;

    public async Task<ClassificationOutcome> HandleAsync(CancellationToken cancellationToken)
    {
        var reviews = await context.Reviews
            .Where(review => review.Status == ReviewStatus.Pending)
            .OrderBy(review => review.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        if (reviews.Count == 0)
        {
            return ClassificationOutcome.NothingPending;
        }

        var outcome = await ClassifyAsync(reviews, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return outcome;
    }

    private async Task<ClassificationOutcome> ClassifyAsync(List<Review> reviews, CancellationToken cancellationToken)
    {
        try
        {
            var texts = reviews.Select(review => new ReviewText(review.Title, review.Content)).ToList();
            var results = await classifier.ClassifyAsync(texts, cancellationToken);
            var classifiedAt = timeProvider.GetUtcNow();

            foreach (var (review, categories) in reviews.Zip(results))
            {
                review.Classify(categories, classifier.ModelVersion, classifiedAt);
            }

            return ClassificationOutcome.Classified;
        }
        catch (EmbeddingServiceUnavailableException exception)
        {
            // Not the reviews' fault: they stay pending and keep all their attempts.
            logger.LogWarning("Embedding service is unavailable: {Reason}", exception.Message);
            return ClassificationOutcome.Failed;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Classification of {Count} reviews failed", reviews.Count);
            foreach (var review in reviews)
            {
                review.RecordFailure(exception.Message);
            }

            return ClassificationOutcome.Failed;
        }
    }
}
