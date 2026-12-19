using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Application.Imports;
using ReviewAnalysis.Application.Reports;
using ReviewAnalysis.Domain;

namespace ReviewAnalysis.IntegrationTests;

/// <summary>
/// Follows reviews from the CSV file to the reports, only through the HTTP API and with the worker running.
/// Everything is real except Foundry, whose vectors for these hand-written reviews were recorded in parity.json.
/// </summary>
[Collection(ApiCollection.Name)]
public class EndToEndTests(ApiFactory database)
{
    [Fact]
    public async Task Imported_reviews_are_classified_and_reported()
    {
        await using var api = new EndToEndApi(database.ConnectionString);
        using var client = api.CreateClient();

        Assert.Equal(new ImportResult(Added: 9, Skipped: 0, Invalid: 1), await ImportAsync(client));
        var status = await WaitUntilNothingIsPendingAsync(client);
        Assert.Equal((9, 0, true), (status.Classified, status.Failed, status.EmbeddingServiceAvailable));

        var apps = await client.GetAsync<List<AppListItem>>("/api/apps");
        Assert.Equal([("Sample Bank", 1), ("Sample Notes", 8)], apps.Select(app => (app.Name, app.ReviewCount)));
        var notesId = apps.Single(app => app.Name == "Sample Notes").Id;

        var report = await client.GetAsync<AppReport>($"/api/apps/{notesId}/report");
        // The two happy reviews have four and five stars, so the report leaves them out.
        Assert.Equal((6, 0, 0m), (report.ClassifiedReviews, report.WithoutCategory, report.WithoutCategoryPercentage));
        Assert.Equal(
            [
                (Category.Pricing, 3, 50m),
                (Category.Bug, 2, 33.3m),
                (Category.Support, 2, 33.3m),
                (Category.Performance, 1, 16.7m),
                (Category.Login, 1, 16.7m),
                (Category.Ads, 1, 16.7m)
            ],
            report.Categories.Select(c => (c.Category, c.Count, c.Percentage)));
        Assert.Equal(["Cancel", "Paywall", "Too expensive"], report.Categories[0].Examples.Select(e => e.Title));

        var comparison = await client.GetAsync<VersionComparison>(
            $"/api/apps/{notesId}/versions/compare?from=1.0&to=2.0");
        Assert.Equal((Category.Pricing, 75m), (comparison.Categories[0].Category, comparison.Categories[0].Change));
        Assert.Equal((Category.Login, -50m), (comparison.Categories[^1].Category, comparison.Categories[^1].Change));

        var loginReviews = await client.GetAsync<ReviewPage>($"/api/apps/{notesId}/reviews?category=Login");
        Assert.Equal("Locked out", Assert.Single(loginReviews.Items).Title);

        Assert.Equal(new ImportResult(Added: 0, Skipped: 9, Invalid: 1), await ImportAsync(client));
        Assert.Equal(0, (await client.GetAsync<SystemStatus>("/api/status")).Pending);
    }

    private static async Task<ImportResult?> ImportAsync(HttpClient client)
    {
        using var response = await client.PostAsync("/api/imports", content: null);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ImportResult>();
    }

    // Shorter than the worker's one-minute fallback check, so this only succeeds if the import's signal woke it.
    private static async Task<SystemStatus> WaitUntilNothingIsPendingAsync(HttpClient client)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (true)
        {
            var status = await client.GetAsync<SystemStatus>("/api/status");
            if (status.Pending == 0)
            {
                return status;
            }

            Assert.True(DateTime.UtcNow < deadline, $"{status.Pending} reviews are still pending.");
            await Task.Delay(50);
        }
    }

    private sealed class EndToEndApi(string connectionString) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Its own database: the worker would otherwise classify the reviews of other tests.
            var database = new NpgsqlConnectionStringBuilder(connectionString) { Database = $"e2e_{Guid.NewGuid():N}" };
            builder.UseSetting("ConnectionStrings:Database", database.ConnectionString);
            builder.UseSetting("CsvReviewSource:Path", Path.Combine(AppContext.BaseDirectory, "TestData", "end-to-end.csv"));
            builder.UseSetting("Classifier:ModelPath", ApiFactory.ModelPath);
            builder.ConfigureTestServices(services =>
                services.AddSingleton<IEmbeddingService>(new RecordedEmbeddingService()));
        }
    }

    private sealed class RecordedEmbeddingService : IEmbeddingService
    {
        public string ServerName => "Fake";

        public string? ModelVariant => null;

        private readonly Dictionary<string, double[]> _embeddings = JsonSerializer
            .Deserialize<List<Recording>>(
                File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "parity.json")), JsonSerializerOptions.Web)!
            .ToDictionary(recording => recording.ModelInput, recording => recording.Embedding);

        public Task<IReadOnlyList<double[]>> EmbedAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<double[]>>(inputs.Select(input => _embeddings[input]).ToList());

        public Task<bool> IsAvailableAsync(CancellationToken cancellationToken) => Task.FromResult(true);

        private sealed record Recording(string ModelInput, double[] Embedding);
    }
}
