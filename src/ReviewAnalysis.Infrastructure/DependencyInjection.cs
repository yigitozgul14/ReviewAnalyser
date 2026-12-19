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

        services.AddEmbedding(configuration.GetSection(EmbeddingOptions.SectionName));

        // One signal object for the whole application: the import notifies the same one the worker waits on.
        services.AddSingleton<IClassificationSignal, ChannelClassificationSignal>();
        services.AddHostedService<ClassificationWorker>();
    }

    private static void AddEmbedding(this IServiceCollection services, IConfigurationSection section)
    {
        services.AddOptions<EmbeddingOptions>()
            .Bind(section)
            .Validate(options => options.BaseUrl is { IsAbsoluteUri: true }, "Embedding:BaseUrl must be an absolute URL.")
            .ValidateOnStart();

        var client = section.GetValue<EmbeddingServer>(nameof(EmbeddingOptions.Server)) switch
        {
            EmbeddingServer.Foundry => services.AddHttpClient<IEmbeddingService, FoundryEmbeddingService>(Configure),
            _ => services.AddHttpClient<IEmbeddingService, LlamaCppEmbeddingService>(Configure)
        };
        client.AddStandardResilienceHandler(options =>
        {
            // The defaults (10 s per attempt, 30 s in total) are too short for a batch of 16 reviews on a slow processor.
            options.AttemptTimeout.Timeout = TimeSpan.FromMinutes(2);
            options.TotalRequestTimeout.Timeout = TimeSpan.FromMinutes(5);
            options.CircuitBreaker.SamplingDuration = TimeSpan.FromMinutes(4);
        });

        static void Configure(IServiceProvider provider, HttpClient client)
        {
            client.BaseAddress = provider.GetRequiredService<IOptions<EmbeddingOptions>>().Value.BaseUrl;
            // The resilience handler is responsible for timeouts.
            client.Timeout = Timeout.InfiniteTimeSpan;
        }
    }
}
