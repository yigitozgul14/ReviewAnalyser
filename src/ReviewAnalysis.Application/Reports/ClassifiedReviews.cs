using Microsoft.EntityFrameworkCore;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Application.Reports;

/// <summary>Query parts shared by the report and the version comparison.</summary>
internal static class ClassifiedReviews
{
    private const int ExamplesPerCategory = 3;

    public static IQueryable<Review> ClassifiedReviewsOf(this IAppDbContext context, int appId, int maxRating) =>
        context.Reviews.AsNoTracking()
            .Where(review => review.AppId == appId
                && review.Status == ReviewStatus.Classified
                && review.Rating <= maxRating);

    /// <summary>Counts the reviews of each category in the database and picks the newest ones as examples.</summary>
    public static Task<List<CategoryCount>> CountByCategoryAsync(
        this IQueryable<Review> reviews, CancellationToken cancellationToken) =>
        reviews
            .SelectMany(review => review.Categories, (review, category) => new { category.Category, Review = review })
            .GroupBy(item => item.Category)
            .Select(group => new CategoryCount(
                group.Key,
                group.Count(),
                group.OrderByDescending(item => item.Review.ReviewedAt)
                    .ThenByDescending(item => item.Review.Id)
                    .Take(ExamplesPerCategory)
                    .Select(item => new ExampleReview(
                        item.Review.Id,
                        item.Review.Rating,
                        item.Review.Version,
                        item.Review.Title,
                        item.Review.Content,
                        item.Review.ReviewedAt))
                    .ToList()))
            .ToListAsync(cancellationToken);

    public static decimal Percentage(int count, int total) =>
        total == 0 ? 0 : Math.Round(100m * count / total, 1);
}

internal sealed record CategoryCount(Category Category, int Count, IReadOnlyList<ExampleReview> Examples);

public sealed record ExampleReview(
    int Id, int Rating, string? Version, string Title, string Content, DateTimeOffset ReviewedAt);
