using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Domain;

namespace ReviewAnalysis.IntegrationTests;

// The clock only moves when a test moves it, so anything that happens without Advance was caused by a signal or the start.
[Collection(ApiCollection.Name)]
public sealed class WorkerTests(ApiFactory factory) : IAsyncLifetime
{
    private WorkerHost _host = null!;

    public async Task InitializeAsync() => _host = await WorkerHost.CreateAsync(factory.ConnectionString);

    public Task DisposeAsync() => _host.DisposeAsync().AsTask();

    [Fact]
    public async Task Pending_reviews_are_processed_at_startup_in_batches_of_at_most_16()
    {
        await _host.AddReviewsAsync(35);

        await _host.StartWorkerAsync();

        await _host.WaitForReviewsAsync(review => review.Status == ReviewStatus.Classified);
        Assert.Equal([16, 16, 3], _host.Embeddings.Requests);
    }

    [Fact]
    public async Task Signal_starts_processing_immediately()
    {
        await _host.StartWorkerAsync();
        await _host.AddReviewsAsync(2);

        _host.Signal.Notify();

        await _host.WaitForReviewsAsync(review => review.Status == ReviewStatus.Classified);
        Assert.All(await _host.GetReviewsAsync(), review => Assert.Equal(_host.Time.GetUtcNow(), review.ClassifiedAt));
    }

    [Fact]
    public async Task Reviews_without_a_signal_are_found_by_the_fallback_check()
    {
        await _host.StartWorkerAsync();
        await WorkerHost.LetWorkerRunAsync();
        await _host.AddReviewsAsync(1);
        await WorkerHost.LetWorkerRunAsync();
        Assert.Empty(_host.Embeddings.Requests);

        _host.Time.Advance(TimeSpan.FromMinutes(1));

        await _host.WaitForReviewsAsync(review => review.Status == ReviewStatus.Classified);
    }

    [Fact]
    public async Task Unavailable_service_costs_no_attempt_and_signals_do_not_shorten_the_wait()
    {
        _host.Embeddings.Failure = new EmbeddingServiceUnavailableException("down");
        await _host.AddReviewsAsync(1);
        await _host.StartWorkerAsync();
        await WorkerHost.LetWorkerRunAsync();

        _host.Signal.Notify();
        _host.Time.Advance(TimeSpan.FromSeconds(59));
        await WorkerHost.LetWorkerRunAsync();

        Assert.Single(_host.Embeddings.Requests);
        var review = Assert.Single(await _host.GetReviewsAsync());
        Assert.Equal((ReviewStatus.Pending, 0), (review.Status, review.AttemptCount));

        _host.Embeddings.Failure = null;
        _host.Time.Advance(TimeSpan.FromSeconds(1));

        await _host.WaitForReviewsAsync(r => r.Status == ReviewStatus.Classified);
    }

    [Fact]
    public async Task Error_from_a_working_service_costs_an_attempt_until_the_review_fails()
    {
        _host.Embeddings.Failure = new InvalidDataException("bad answer");
        await _host.AddReviewsAsync(1);
        await _host.StartWorkerAsync();

        await _host.WaitForReviewsAsync(review => review.AttemptCount == 1);
        Assert.Equal(ReviewStatus.Pending, Assert.Single(await _host.GetReviewsAsync()).Status);

        await _host.WaitForReviewsAsync(
            review => review.Status == ReviewStatus.Failed, advancePerCheck: TimeSpan.FromSeconds(30));
        Assert.Equal("bad answer", Assert.Single(await _host.GetReviewsAsync()).LastError);
        Assert.Equal(Review.MaxAttempts, _host.Embeddings.Requests.Count);
    }

    [Fact]
    public async Task Failed_reviews_and_results_of_an_older_model_are_redone_at_startup()
    {
        await _host.AddReviewsAsync(1, review => review.Classify([Category.Ads], "older-model", _host.Time.GetUtcNow()));
        await _host.AddReviewsAsync(1, review =>
        {
            for (var i = 0; i < Review.MaxAttempts; i++)
            {
                review.RecordFailure("bad answer");
            }
        });

        await _host.StartWorkerAsync();

        await _host.WaitForReviewsAsync(review =>
            review is { Status: ReviewStatus.Classified, AttemptCount: 0 } && review.ModelVersion != "older-model");
        Assert.Equal([2], _host.Embeddings.Requests);
    }
}
