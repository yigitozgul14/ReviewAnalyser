using Microsoft.EntityFrameworkCore;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Application.Reports;

/// <param name="From">First day, in UTC.</param>
/// <param name="To">Last day, in UTC; included.</param>
/// <param name="MaxRating">Reviews with more stars are left out; see <see cref="ReportDefaults.MaxRating"/>.</param>
public sealed record GetAppReportQuery(int AppId, string? Version, DateOnly? From, DateOnly? To, int MaxRating);

/// <param name="ClassifiedReviews">All percentages are calculated over this number.</param>
/// <param name="WithoutCategory">Reviews that report no known problem: positive ones and other topics.</param>
public sealed record AppReport(
    int AppId,
    string AppName,
    int MaxRating,
    int ClassifiedReviews,
    int WithoutCategory,
    decimal WithoutCategoryPercentage,
    IReadOnlyList<CategoryReport> Categories);

public sealed record CategoryReport(
    Category Category, int Count, decimal Percentage, bool LowConfidence, IReadOnlyList<ExampleReview> Examples);

public sealed class GetAppReportHandler(IAppDbContext context)
{
    /// <summary>Returns null when the app does not exist.</summary>
    public async Task<AppReport?> HandleAsync(GetAppReportQuery query, CancellationToken cancellationToken)
    {
        var app = await context.Apps.AsNoTracking()
            .SingleOrDefaultAsync(app => app.Id == query.AppId, cancellationToken);
        if (app is null)
        {
            return null;
        }

        var reviews = Filter(context.ClassifiedReviewsOf(query.AppId, query.MaxRating), query);

        var total = await reviews.CountAsync(cancellationToken);
        var withoutCategory = await reviews.CountAsync(review => !review.Categories.Any(), cancellationToken);
        var categories = await reviews.CountByCategoryAsync(cancellationToken);

        return new AppReport(
            app.Id,
            app.Name,
            query.MaxRating,
            total,
            withoutCategory,
            ClassifiedReviews.Percentage(withoutCategory, total),
            categories
                .OrderByDescending(category => category.Count)
                .ThenBy(category => category.Category)
                .Select(category => new CategoryReport(
                    category.Category,
                    category.Count,
                    ClassifiedReviews.Percentage(category.Count, total),
                    CategoryConfidence.IsLow(category.Category),
                    category.Examples))
                .ToList());
    }

    private static IQueryable<Review> Filter(IQueryable<Review> reviews, GetAppReportQuery query)
    {
        if (query.Version is { } version)
        {
            reviews = reviews.Where(review => review.Version == version);
        }

        if (query.From is { } from)
        {
            var start = new DateTimeOffset(from, TimeOnly.MinValue, TimeSpan.Zero);
            reviews = reviews.Where(review => review.ReviewedAt >= start);
        }

        if (query.To is { } to)
        {
            var end = new DateTimeOffset(to, TimeOnly.MaxValue, TimeSpan.Zero);
            reviews = reviews.Where(review => review.ReviewedAt <= end);
        }

        return reviews;
    }
}
