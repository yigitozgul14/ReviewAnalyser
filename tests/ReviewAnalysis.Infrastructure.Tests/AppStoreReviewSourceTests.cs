using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Infrastructure.ReviewSources;

namespace ReviewAnalysis.Infrastructure.Tests;

/// <summary>The answers have the same shape as Apple's, with hand-written reviews.</summary>
public class AppStoreReviewSourceTests
{
    private const string Lookup = """{"resultCount":1,"results":[{"trackName":"Sample App","primaryGenreName":"Health & Fitness"}]}""";
    private const string EmptyFeed = """{"feed":{"author":{}}}""";

    private readonly List<string> _requests = [];

    [Fact]
    public async Task Feed_entry_is_converted_to_an_incoming_review()
    {
        var result = await ReadAsync(Lookup, Feed(Entry("7")), EmptyFeed);

        var expected = new IncomingReview(
            "100", "Sample App", "Health & Fitness", "7", 2, "1.2.0", "Crash", "It crashes.",
            new DateTimeOffset(2026, 12, 5, 20, 47, 0, TimeSpan.FromHours(-7)), "us");
        Assert.Equal(expected, Assert.Single(result!.Reviews));
    }

    [Fact]
    public async Task Pages_are_read_until_an_empty_one()
    {
        var result = await ReadAsync(Lookup, Feed(Entry("1"), Entry("2")), Feed(Entry("3")), EmptyFeed);

        Assert.Equal(["1", "2", "3"], result!.Reviews.Select(review => review.StoreReviewId));
        Assert.Equal(
            [
                "/lookup?id=100&country=us",
                "/us/rss/customerreviews/page=1/id=100/sortby=mostrecent/json",
                "/us/rss/customerreviews/page=2/id=100/sortby=mostrecent/json",
                "/us/rss/customerreviews/page=3/id=100/sortby=mostrecent/json"
            ],
            _requests);
    }

    [Fact]
    public async Task No_more_than_ten_pages_are_requested()
    {
        var pages = Enumerable.Range(1, 11).Select(page => Feed(Entry($"{page}")));

        var result = await ReadAsync([Lookup, .. pages]);

        Assert.Equal(10, result!.Reviews.Count);
    }

    [Fact]
    public async Task Single_review_that_is_not_in_an_array_is_read()
    {
        var result = await ReadAsync(Lookup, $$$"""{"feed":{"entry":{{{Entry("1")}}}}}""", EmptyFeed);

        Assert.Single(result!.Reviews);
    }

    [Fact]
    public async Task Unreadable_entry_is_counted_and_the_others_are_kept()
    {
        var result = await ReadAsync(Lookup, Feed(Entry("1"), """{"id":{"label":"2"}}"""), EmptyFeed);

        Assert.Equal((1, 1), (result!.Reviews.Count, result.UnreadableRowCount));
    }

    [Fact]
    public async Task Unknown_app_returns_null() =>
        Assert.Null(await ReadAsync("""{"resultCount":0,"results":[]}"""));

    [Fact]
    public async Task Answer_that_is_not_json_means_unavailable() =>
        await Assert.ThrowsAsync<ReviewSourceUnavailableException>(() => ReadAsync("<html>Error</html>"));

    [Fact]
    public async Task Error_status_means_unavailable() =>
        await Assert.ThrowsAsync<ReviewSourceUnavailableException>(() => ReadAsync());

    private static string Entry(string id) =>
        $$$"""
        {"id":{"label":"{{{id}}}"},"title":{"label":"Crash"},"content":{"label":"It crashes.","attributes":{"type":"text"}},
         "im:rating":{"label":"2"},"im:version":{"label":"1.2.0"},"updated":{"label":"2026-12-05T20:47:00-07:00"},
         "author": {"name": {"label":"someone"} } }
        """;

    private static string Feed(params string[] entries) => $$$"""{"feed":{"entry":[{{{string.Join(",", entries)}}}]}}""";

    /// <summary>Answers the requests with the given bodies in order, then with 503.</summary>
    private async Task<ReviewSourceResult?> ReadAsync(params string[] answers)
    {
        using var client = new HttpClient(new QueueHandler(new Queue<string>(answers), _requests))
        {
            BaseAddress = new Uri("http://localhost")
        };

        return await new AppStoreReviewSource(client, "100", "us", NullLogger<AppStoreReviewSource>.Instance)
            .ReadAsync(CancellationToken.None);
    }

    private sealed class QueueHandler(Queue<string> answers, List<string> requests) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            requests.Add(request.RequestUri!.PathAndQuery);

            return Task.FromResult(answers.TryDequeue(out var answer)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer) }
                : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }
}
