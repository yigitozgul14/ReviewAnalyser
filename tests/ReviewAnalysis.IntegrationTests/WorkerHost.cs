using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ReviewAnalysis.Application;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Domain;
using ReviewAnalysis.Infrastructure;
using ReviewAnalysis.Infrastructure.Persistence;

namespace ReviewAnalysis.IntegrationTests;

/// <summary>The real worker and handlers on their own empty database, with a fake clock and fake embeddings.</summary>
internal sealed class WorkerHost : IAsyncDisposable
{
    private readonly ServiceProvider _services;
    private readonly App _app = new("app", "Sample App", "Productivity");
    private IHostedService? _worker;
    private int _reviewNumber;

    private WorkerHost(ServiceProvider services) => _services = services;

    public FakeTimeProvider Time { get; private init; } = null!;

    public FakeEmbeddingService Embeddings { get; private init; } = null!;

    public IClassificationSignal Signal => _services.GetRequiredService<IClassificationSignal>();

    public static async Task<WorkerHost> CreateAsync(string connectionString)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Database"] = new NpgsqlConnectionStringBuilder(connectionString)
            {
                Database = $"worker_{Guid.NewGuid():N}"
            }.ConnectionString,
            ["Classifier:ModelPath"] = ApiFactory.ModelPath,
            ["Embedding:BaseUrl"] = "http://localhost"
        }).Build();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero));
        var embeddings = new FakeEmbeddingService();

        var services = new ServiceCollection()
            .AddLogging()
            .AddApplication()
            .AddInfrastructure(configuration)
            .AddSingleton<TimeProvider>(time)
            .AddSingleton<IEmbeddingService>(embeddings)
            .BuildServiceProvider();
        await services.InitializeInfrastructureAsync();

        return new WorkerHost(services) { Time = time, Embeddings = embeddings };
    }

    public Task StartWorkerAsync()
    {
        _worker = _services.GetRequiredService<IHostedService>();
        return _worker.StartAsync(CancellationToken.None);
    }

    /// <summary>Stores new pending reviews; <paramref name="change"/> can move them to another status first.</summary>
    public async Task AddReviewsAsync(int count, Action<Review>? change = null)
    {
        await using var scope = _services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var app = await context.Apps.SingleOrDefaultAsync() ?? _app;

        for (var i = 0; i < count; i++)
        {
            var review = new Review(app, $"{++_reviewNumber}", 1, "1.0", "Crash", "It crashes.", Time.GetUtcNow(), "us");
            change?.Invoke(review);
            context.Reviews.Add(review);
        }

        await context.SaveChangesAsync();
    }

    public async Task<List<Review>> GetReviewsAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .Reviews.AsNoTracking().OrderBy(review => review.Id).ToListAsync();
    }

    public async Task WaitForReviewsAsync(Predicate<Review> condition, TimeSpan? advancePerCheck = null)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!(await GetReviewsAsync()).TrueForAll(condition))
        {
            Assert.True(DateTime.UtcNow < deadline, "The worker did not reach the expected state in time.");
            if (advancePerCheck is { } step)
            {
                Time.Advance(step);
            }

            await Task.Delay(20);
        }
    }

    /// <summary>Gives the worker real time to do something it is not supposed to do.</summary>
    public static Task LetWorkerRunAsync() => Task.Delay(500);

    public async ValueTask DisposeAsync()
    {
        if (_worker is not null)
        {
            await _worker.StopAsync(CancellationToken.None);
        }

        await using (var scope = _services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureDeletedAsync();
        }

        await _services.DisposeAsync();
    }
}

internal sealed class FakeEmbeddingService : IEmbeddingService
{
    /// <summary>When set, every request fails with it.</summary>
    public volatile Exception? Failure;

    public string ServerName => "Fake";

    public string? ModelVariant => null;

    /// <summary>The number of inputs in each request.</summary>
    public ConcurrentQueue<int> Requests { get; } = new();

    public Task<IReadOnlyList<double[]>> EmbedAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken)
    {
        Requests.Enqueue(inputs.Count);

        return Failure is { } failure
            ? Task.FromException<IReadOnlyList<double[]>>(failure)
            : Task.FromResult<IReadOnlyList<double[]>>(
                inputs.Select(_ => Enumerable.Repeat(1.0, 1024).ToArray()).ToList());
    }

    public Task<bool> IsAvailableAsync(CancellationToken cancellationToken) => Task.FromResult(Failure is null);
}
