namespace ReviewAnalysis.Application.Abstractions;

/// <summary>A review as delivered by any source, before it is checked and stored.</summary>
public sealed record IncomingReview(
    string StoreAppId,
    string AppName,
    string StoreCategory,
    string StoreReviewId,
    int Rating,
    string? Version,
    string Title,
    string Content,
    DateTimeOffset ReviewedAt,
    string Country);
