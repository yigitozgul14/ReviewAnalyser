using Microsoft.EntityFrameworkCore;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Application.Reports;

public sealed record SystemStatus(
    int Pending, int Classified, int Failed, string ModelVersion, string EmbeddingServer, bool EmbeddingServiceAvailable);

public sealed class GetStatusHandler(
    IAppDbContext context, ICategoryClassifier classifier, IEmbeddingService embeddingService)
{
    public async Task<SystemStatus> HandleAsync(CancellationToken cancellationToken)
    {
        var counts = await context.Reviews
            .GroupBy(review => review.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.Status, item => item.Count, cancellationToken);

        return new SystemStatus(
            counts.GetValueOrDefault(ReviewStatus.Pending),
            counts.GetValueOrDefault(ReviewStatus.Classified),
            counts.GetValueOrDefault(ReviewStatus.Failed),
            classifier.ModelVersion,
            embeddingService.ServerName,
            await embeddingService.IsAvailableAsync(cancellationToken));
    }
}
