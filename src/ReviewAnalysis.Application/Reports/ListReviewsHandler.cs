using Microsoft.EntityFrameworkCore;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Application.Reports;

public sealed record ListReviewsQuery(int AppId, Category? Category, string? Version, int? MaxRating, int Page, int PageSize);

public sealed record ReviewPage(IReadOnlyList<ReviewListItem> Items, int Page, int PageSize, int TotalCount);

public sealed record ReviewListItem(
    int Id,
    int Rating,
    string? Version,
    string Title,
    string Content,
    DateTimeOffset ReviewedAt,
    ReviewStatus Status,
    IReadOnlyList<Category> Categories);

public sealed class ListReviewsHandler(IAppDbContext context)
{
    /// <summary>Returns null when the app does not exist.</summary>
    public async Task<ReviewPage?> HandleAsync(ListReviewsQuery query, CancellationToken cancellationToken)
    {
        if (!await context.Apps.AnyAsync(app => app.Id == query.AppId, cancellationToken))
        {
            return null;
        }

        var reviews = context.Reviews.AsNoTracking().Where(review => review.AppId == query.AppId);

        if (query.Category is { } category)
        {
            reviews = reviews.Where(review => review.Categories.Any(assigned => assigned.Category == category));
        }

        if (query.Version is { } version)
        {
            reviews = reviews.Where(review => review.Version == version);
        }

        if (query.MaxRating is { } maxRating)
        {
            reviews = reviews.Where(review => review.Rating <= maxRating);
        }

        var totalCount = await reviews.CountAsync(cancellationToken);
        var items = await reviews
            .OrderByDescending(review => review.ReviewedAt)
            .ThenByDescending(review => review.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(review => new ReviewListItem(
                review.Id,
                review.Rating,
                review.Version,
                review.Title,
                review.Content,
                review.ReviewedAt,
                review.Status,
                review.Categories.Select(assigned => assigned.Category).ToList()))
            .ToListAsync(cancellationToken);

        return new ReviewPage(items, query.Page, query.PageSize, totalCount);
    }
}
