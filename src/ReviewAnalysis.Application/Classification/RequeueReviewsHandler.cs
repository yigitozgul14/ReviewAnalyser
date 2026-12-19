using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Application.Classification;

/// <summary>Returns reviews to pending if an older model classified them or if they had failed.</summary>
public sealed class RequeueReviewsHandler(
    IAppDbContext context,
    ICategoryClassifier classifier,
    ILogger<RequeueReviewsHandler> logger)
{
    public async Task HandleAsync(CancellationToken cancellationToken)
    {
        var reviews = await context.Reviews
            .Where(review => review.Status == ReviewStatus.Failed
                || (review.Status == ReviewStatus.Classified && review.ModelVersion != classifier.ModelVersion))
            .ToListAsync(cancellationToken);

        if (reviews.Count == 0)
        {
            return;
        }

        foreach (var review in reviews)
        {
            review.ResetForReclassification();
        }

        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation("{Count} reviews will be classified again with model {ModelVersion}", reviews.Count, classifier.ModelVersion);
    }
}
