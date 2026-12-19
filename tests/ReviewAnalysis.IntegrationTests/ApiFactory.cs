using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ReviewAnalysis.Infrastructure.Classification;
using ReviewAnalysis.Infrastructure.ReviewSources;
using Testcontainers.PostgreSql;

namespace ReviewAnalysis.IntegrationTests;

/// <summary>Runs the real API against a throwaway PostgreSQL container.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:16").Build();

    public static string ModelPath { get; } = Path.Combine(AppContext.BaseDirectory, "model.json");

    public string ConnectionString => _database.GetConnectionString();

    public Task InitializeAsync() => _database.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Database", ConnectionString);
        builder.UseSetting("CsvReviewSource:Path", Path.Combine(AppContext.BaseDirectory, "TestData", "reviews.csv"));
        builder.UseSetting("Classifier:ModelPath", ModelPath);
        // Nothing listens on port 1, so an embedding server running on this machine does not influence the tests.
        builder.UseSetting("Embedding:BaseUrl", "http://127.0.0.1:1");

        // These tests look at pending reviews; the worker would change them in the background. WorkerTests covers it.
        builder.ConfigureTestServices(services =>
        {
            services.Remove(services.Single(service => service.ImplementationType == typeof(ClassificationWorker)));
            services.AddHttpClient(ReviewSourceFactory.AppStoreClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new FakeAppStore());
        });
    }
}
