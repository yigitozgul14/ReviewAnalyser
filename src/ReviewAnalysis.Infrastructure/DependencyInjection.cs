using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Infrastructure.Classification;
using ReviewAnalysis.Infrastructure.Persistence;
using ReviewAnalysis.Infrastructure.ReviewSources;

namespace ReviewAnalysis.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(
            configuration.GetConnectionString("Database")
            ?? throw new InvalidOperationException("Connection string 'Database' is not configured.")));
        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());

        services.Configure<CsvReviewSourceOptions>(configuration.GetSection(CsvReviewSourceOptions.SectionName));
        services.AddHttpClient(ReviewSourceFactory.AppStoreClientName, client =>
                client.BaseAddress = new Uri("https://itunes.apple.com"))
            .AddStandardResilienceHandler();
        services.AddScoped<IReviewSourceFactory, ReviewSourceFactory>();

        services.AddClassification(configuration);

        return services;
    }

    /// <summary>Prepares what the API needs before it accepts requests. The API does not start if any of it fails.</summary>
    public static async Task InitializeInfrastructureAsync(this IServiceProvider services)
    {
        // Resolving the model loads and checks model.json.
        services.GetRequiredService<CategoryModel>();

        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    private static void AddClassification(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ClassifierOptions>(configuration.GetSection(ClassifierOptions.SectionName));
        services.AddSingleton(provider =>
            CategoryModel.Load(provider.GetRequiredService<IOptions<ClassifierOptions>>().Value.ModelPath));
        services.AddScoped<ICategoryClassifier, ModelFileClassifier>();

        services.AddOptions<FoundryOptions>()
            .Bind(configuration.GetSection(FoundryOptions.SectionName))
            .Validate(options => options.BaseUrl is { IsAbsoluteUri: true }, "Foundry:BaseUrl must be an absolute URL.")
            .ValidateOnStart();
        services.AddHttpClient<IEmbeddingService, FoundryEmbeddingService>((provider, client) =>
            {
                client.BaseAddress = provider.GetRequiredService<IOptions<FoundryOptions>>().Value.BaseUrl;
                // The resilience handler below is responsible for timeouts.
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            .AddStandardResilienceHandler(options =>
            {
                // The defaults (10 s per attempt, 30 s in total) are short for the first batch after the model is loaded.
                options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(30);
                options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(100);
                options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(60);
            });

        // One signal object for the whole application: the import notifies the same one the worker waits on.
        services.AddSingleton<IClassificationSignal, ChannelClassificationSignal>();
        services.AddHostedService<ClassificationWorker>();
    }
}
