using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ReviewAnalysis.Application.Reports;
using ReviewAnalysis.Domain;
using ReviewAnalysis.Infrastructure.Persistence;

namespace ReviewAnalysis.IntegrationTests;

/// <summary>Every test gets its own app with ten reviews: four for version 1.0, five for 2.0 and one still pending.</summary>
[Collection(ApiCollection.Name)]
public sealed class ReportTests(ApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();
    private readonly App _app = new(Guid.NewGuid().ToString(), "Report App", "Productivity");
    private int _day;

    public Task InitializeAsync() =>
        AddAsync(
            Classified("1.0", Category.Bug, Category.Login),
            Classified("1.0", Category.Bug),
            Classified("1.0"),
            Classified("1.0"),
            Classified("2.0", Category.Bug),
            Classified("2.0", Category.Pricing),
            Classified("2.0", Category.Pricing),
            Classified("2.0", Category.Pricing, Category.Ads),
            Classified("2.0", Category.Pricing),
            CreateReview("2.0", rating: 1));

    private async Task AddAsync(params Review[] reviews)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (_app.Id != 0)
        {
            context.Attach(_app);
        }

        context.Reviews.AddRange(reviews);
        await context.SaveChangesAsync();
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task App_list_contains_the_app_with_its_review_count()
    {
        var apps = await _client.GetAsync<List<AppListItem>>("/api/apps");

        Assert.Contains(new AppListItem(_app.Id, "Report App", "Productivity", 10), apps);
    }

    [Fact]
    public async Task Report_counts_only_classified_reviews()
    {
        var report = await _client.GetAsync<AppReport>($"/api/apps/{_app.Id}/report");

        Assert.Equal((9, 2, 22.2m), (report.ClassifiedReviews, report.WithoutCategory, report.WithoutCategoryPercentage));
        Assert.Equal(
            [
                (Category.Pricing, 4, 44.4m, false),
                (Category.Bug, 3, 33.3m, false),
                (Category.Login, 1, 11.1m, false),
                (Category.Ads, 1, 11.1m, true)
            ],
            report.Categories.Select(c => (c.Category, c.Count, c.Percentage, c.LowConfidence)));
    }

    [Fact]
    public async Task Report_shows_the_three_newest_examples_of_a_category()
    {
        var report = await _client.GetAsync<AppReport>($"/api/apps/{_app.Id}/report");

        var pricing = report.Categories.Single(c => c.Category == Category.Pricing);
        Assert.Equal(["Review 9", "Review 8", "Review 7"], pricing.Examples.Select(example => example.Title));
    }

    [Theory]
    [InlineData("version=1.0", 4)]
    [InlineData("from=2026-01-03&to=2026-01-05", 3)] // Both days are included.
    [InlineData("version=2.0&to=2026-01-05", 1)]
    [InlineData("version=9.9", 0)]
    public async Task Report_can_be_filtered(string filter, int expectedReviews)
    {
        var report = await _client.GetAsync<AppReport>($"/api/apps/{_app.Id}/report?{filter}");

        Assert.Equal(expectedReviews, report.ClassifiedReviews);
    }

    [Fact]
    public async Task Reviews_with_many_stars_are_only_counted_on_request()
    {
        await AddAsync(Classified("1.0", rating: 5, Category.Pricing));

        var usual = await _client.GetAsync<AppReport>($"/api/apps/{_app.Id}/report");
        var all = await _client.GetAsync<AppReport>($"/api/apps/{_app.Id}/report?maxRating=5");
        var comparison = await _client.GetAsync<VersionComparison>(
            $"/api/apps/{_app.Id}/versions/compare?from=1.0&to=2.0");
        var list = await _client.GetAsync<ReviewPage>($"/api/apps/{_app.Id}/reviews?category=Pricing&maxRating=3");

        Assert.Equal((3, 9), (usual.MaxRating, usual.ClassifiedReviews));
        Assert.Equal((5, 10), (all.MaxRating, all.ClassifiedReviews));
        Assert.Equal(4, comparison.From.ClassifiedReviews);
        Assert.Equal(4, list.TotalCount);
    }

    [Fact]
    public async Task Comparison_puts_the_problem_that_grew_the_most_first()
    {
        var comparison = await _client.GetAsync<VersionComparison>(
            $"/api/apps/{_app.Id}/versions/compare?from=1.0&to=2.0");

        Assert.Equal((new VersionSummary("1.0", 4), new VersionSummary("2.0", 5)), (comparison.From, comparison.To));
        Assert.Equal(
            [
                (Category.Pricing, 0m, 80m, 80m),
                (Category.Ads, 0m, 20m, 20m),
                (Category.Login, 25m, 0m, -25m),
                (Category.Bug, 50m, 20m, -30m)
            ],
            comparison.Categories.Select(c => (c.Category, c.FromPercentage, c.ToPercentage, c.Change)));
        Assert.All(comparison.Categories, c => Assert.NotEmpty(c.Examples));
    }

    [Fact]
    public async Task Review_list_is_paged_and_newest_first()
    {
        var first = await _client.GetAsync<ReviewPage>($"/api/apps/{_app.Id}/reviews?version=2.0&pageSize=4");
        var second = await _client.GetAsync<ReviewPage>($"/api/apps/{_app.Id}/reviews?version=2.0&pageSize=4&page=2");

        Assert.Equal((6, 6), (first.TotalCount, second.TotalCount));
        Assert.Equal(["Review 10", "Review 9", "Review 8", "Review 7"], first.Items.Select(item => item.Title));
        Assert.Equal(["Review 6", "Review 5"], second.Items.Select(item => item.Title));
        Assert.Equal(ReviewStatus.Pending, first.Items[0].Status);
    }

    [Fact]
    public async Task Review_list_filtered_by_category_still_shows_all_categories_of_a_review()
    {
        var page = await _client.GetAsync<ReviewPage>($"/api/apps/{_app.Id}/reviews?category=Login");

        Assert.Equal([Category.Bug, Category.Login], Assert.Single(page.Items).Categories.Order());
    }

    [Theory]
    [InlineData("/api/apps/{0}/versions/compare?from=1.0&to=9.9", HttpStatusCode.NotFound)]
    [InlineData("/api/apps/{0}/versions/compare?from=1.0", HttpStatusCode.BadRequest)]
    [InlineData("/api/apps/{0}/reviews?page=0", HttpStatusCode.BadRequest)]
    [InlineData("/api/apps/{0}/reviews?pageSize=101", HttpStatusCode.BadRequest)]
    [InlineData("/api/apps/{0}/report?maxRating=6", HttpStatusCode.BadRequest)]
    [InlineData("/api/apps/{0}/reviews?category=unknown", HttpStatusCode.BadRequest)]
    [InlineData("/api/apps/{0}/report?from=yesterday", HttpStatusCode.BadRequest)]
    [InlineData("/api/apps/0/report", HttpStatusCode.NotFound)]
    [InlineData("/api/apps/0/reviews", HttpStatusCode.NotFound)]
    public async Task Unusable_request_is_answered_with_problem_details(string url, HttpStatusCode expected)
    {
        using var response = await _client.GetAsync(string.Format(url, _app.Id));

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Status_shows_counts_model_version_and_that_the_embedding_service_is_down()
    {
        var status = await _client.GetAsync<SystemStatus>("/api/status");

        // Other tests use the same database, so only the minimum is known.
        Assert.True(status is { Pending: >= 1, Classified: >= 9 });
        Assert.Matches("^[0-9a-f]{12}-q8$", status.ModelVersion);
        Assert.Equal("LlamaCpp", status.EmbeddingServer);
        Assert.False(status.EmbeddingServiceAvailable);
    }

    private Review Classified(string version, params Category[] categories) => Classified(version, rating: 1, categories);

    private Review Classified(string version, int rating, params Category[] categories)
    {
        var review = CreateReview(version, rating);
        review.Classify(categories, "0123456789ab", new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero));
        return review;
    }

    // "Review 1" is from noon on January 1st, "Review 2" from January 2nd, and so on.
    private Review CreateReview(string version, int rating)
    {
        _day++;
        return new Review(
            _app, Guid.NewGuid().ToString(), rating, version, $"Review {_day}", "Sample content.",
            new DateTimeOffset(2026, 1, _day, 12, 0, 0, TimeSpan.Zero), "us");
    }
}
