using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Application.Imports;
using ReviewAnalysis.Domain;
using ReviewAnalysis.Infrastructure.Persistence;

namespace ReviewAnalysis.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ImportTests(ApiFactory factory)
{
    [Fact]
    public async Task Endpoint_imports_the_csv_once()
    {
        using var client = factory.CreateClient();

        Assert.Equal(new ImportResult(Added: 3, Skipped: 0, Invalid: 1), await PostImportAsync(client));
        Assert.Equal(new ImportResult(Added: 0, Skipped: 3, Invalid: 1), await PostImportAsync(client));

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var reviews = await context.Reviews
            .Include(review => review.App)
            .Where(review => review.StoreReviewId.StartsWith("csv-"))
            .OrderBy(review => review.StoreReviewId)
            .ToListAsync();

        Assert.Equal(["csv-1", "csv-2", "csv-3"], reviews.Select(review => review.StoreReviewId));
        Assert.Equal(["Sample Notes", "Sample Notes", "Sample Bank"], reviews.Select(review => review.App.Name));
        Assert.All(reviews, review => Assert.Equal(ReviewStatus.Pending, review.Status));
        Assert.Null(reviews[1].Version);
    }

    [Fact]
    public async Task Repeated_and_unusable_reviews_are_counted_and_not_stored()
    {
        var valid = CreateIncoming();

        var result = await ImportAsync(
            [valid, valid, CreateIncoming() with { Rating = 0 }, CreateIncoming() with { Content = " " }],
            unreadable: 2);

        Assert.Equal(new ImportResult(Added: 1, Skipped: 1, Invalid: 4), result);
    }

    [Fact]
    public async Task Later_import_reuses_the_stored_app()
    {
        var first = CreateIncoming();
        await ImportAsync([first]);

        var result = await ImportAsync([first, CreateIncoming() with { StoreAppId = first.StoreAppId }]);

        Assert.Equal(new ImportResult(Added: 1, Skipped: 1, Invalid: 0), result);
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await context.Apps.CountAsync(app => app.StoreAppId == first.StoreAppId));
        Assert.Equal(2, await context.Reviews.CountAsync(review => review.App.StoreAppId == first.StoreAppId));
    }

    private static async Task<ImportResult?> PostImportAsync(HttpClient client)
    {
        using var response = await client.PostAsync("/api/imports", content: null);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ImportResult>();
    }

    private async Task<ImportResult> ImportAsync(IReadOnlyList<IncomingReview> reviews, int unreadable = 0)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var handler = new ImportReviewsHandler(
            scope.ServiceProvider.GetRequiredService<IAppDbContext>(),
            scope.ServiceProvider.GetRequiredService<IClassificationSignal>(),
            NullLogger<ImportReviewsHandler>.Instance);

        var source = new FakeReviewSource(new ReviewSourceResult(reviews, unreadable));
        return (await handler.HandleAsync(source, CancellationToken.None))!;
    }

    private static IncomingReview CreateIncoming() =>
        new(
            StoreAppId: Guid.NewGuid().ToString(),
            AppName: "Sample App",
            StoreCategory: "Productivity",
            StoreReviewId: Guid.NewGuid().ToString(),
            Rating: 1,
            Version: "1.2.0",
            Title: "Crash",
            Content: "It crashes on login.",
            ReviewedAt: new DateTimeOffset(2026, 12, 5, 20, 0, 0, TimeSpan.Zero),
            Country: "us");

    private sealed class FakeReviewSource(ReviewSourceResult result) : IReviewSource
    {
        public Task<ReviewSourceResult?> ReadAsync(CancellationToken cancellationToken) =>
            Task.FromResult<ReviewSourceResult?>(result);
    }
}
