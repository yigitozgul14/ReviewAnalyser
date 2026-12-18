namespace ReviewAnalysis.Domain.Tests;

internal static class TestData
{
    public static Review CreateReview(
        int rating = 1,
        string? version = "1.2.0",
        string content = "It crashes on startup.",
        DateTimeOffset? reviewedAt = null) =>
        new(
            new App("100", "Sample App", "Productivity"),
            storeReviewId: "1",
            rating,
            version,
            title: "Crash",
            content,
            reviewedAt ?? new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
            country: "us");
}
