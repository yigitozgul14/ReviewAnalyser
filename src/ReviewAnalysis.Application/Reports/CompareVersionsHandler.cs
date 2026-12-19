using Microsoft.EntityFrameworkCore;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Application.Reports;

public sealed record CompareVersionsQuery(int AppId, string FromVersion, string ToVersion, int MaxRating);

/// <param name="Categories">Ordered by change: the problems that grew the most come first.</param>
public sealed record VersionComparison(
    VersionSummary From, VersionSummary To, IReadOnlyList<CategoryChange> Categories);

public sealed record VersionSummary(string Version, int ClassifiedReviews);

/// <param name="Change">Difference of the two percentages, in percentage points.</param>
/// <param name="Examples">From the newer version, or from the older one if the problem is gone.</param>
public sealed record CategoryChange(
    Category Category,
    int FromCount,
    decimal FromPercentage,
    int ToCount,
    decimal ToPercentage,
    decimal Change,
    bool LowConfidence,
    IReadOnlyList<ExampleReview> Examples);

public sealed class CompareVersionsHandler(IAppDbContext context)
{
    /// <summary>Returns null when one of the versions has no classified review, because nothing can be compared then.</summary>
    public async Task<VersionComparison?> HandleAsync(CompareVersionsQuery query, CancellationToken cancellationToken)
    {
        var (fromTotal, fromCounts) = await CountAsync(query, query.FromVersion, cancellationToken);
        var (toTotal, toCounts) = await CountAsync(query, query.ToVersion, cancellationToken);
        if (fromTotal == 0 || toTotal == 0)
        {
            return null;
        }

        var changes = fromCounts.Keys.Union(toCounts.Keys)
            .Select(category => CreateChange(
                category, fromCounts.GetValueOrDefault(category), fromTotal, toCounts.GetValueOrDefault(category), toTotal))
            .OrderByDescending(change => change.Change)
            .ThenBy(change => change.Category)
            .ToList();

        return new VersionComparison(
            new VersionSummary(query.FromVersion, fromTotal), new VersionSummary(query.ToVersion, toTotal), changes);
    }

    private async Task<(int Total, Dictionary<Category, CategoryCount> Counts)> CountAsync(
        CompareVersionsQuery query, string version, CancellationToken cancellationToken)
    {
        var reviews = context.ClassifiedReviewsOf(query.AppId, query.MaxRating)
            .Where(review => review.Version == version);
        var total = await reviews.CountAsync(cancellationToken);
        var counts = await reviews.CountByCategoryAsync(cancellationToken);

        return (total, counts.ToDictionary(count => count.Category));
    }

    private static CategoryChange CreateChange(
        Category category, CategoryCount? from, int fromTotal, CategoryCount? to, int toTotal)
    {
        var fromPercentage = ClassifiedReviews.Percentage(from?.Count ?? 0, fromTotal);
        var toPercentage = ClassifiedReviews.Percentage(to?.Count ?? 0, toTotal);

        return new CategoryChange(
            category,
            from?.Count ?? 0,
            fromPercentage,
            to?.Count ?? 0,
            toPercentage,
            toPercentage - fromPercentage,
            CategoryConfidence.IsLow(category),
            (to ?? from)!.Examples);
    }
}
