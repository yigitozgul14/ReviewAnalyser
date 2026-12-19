using System.Net;

namespace ReviewAnalysis.IntegrationTests;

/// <summary>Knows one app, 900100 in the US store, with two reviews. App 900500 makes it fail.</summary>
internal sealed class FakeAppStore : HttpMessageHandler
{
    private const string Feed = """
        {"feed":{"entry":[
          {"id":{"label":"fake-store-1"},"title":{"label":"Crash"},"content":{"label":"It crashes."},"im:rating":{"label":"1"},
           "im:version":{"label":"1.0"},"updated":{"label":"2026-12-05T20:47:00-07:00"}},
          {"id":{"label":"fake-store-2"},"title":{"label":"Nice"},"content":{"label":"I like it."},"im:rating":{"label":"5"},
           "im:version":{"label":"1.0"},"updated":{"label":"2026-12-06T20:47:00-07:00"}}]}}
        """;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var answer = request.RequestUri!.PathAndQuery switch
        {
            "/lookup?id=900100&country=us" =>
                """{"results":[{"trackName":"Store App","primaryGenreName":"Health & Fitness"}]}""",
            "/us/rss/customerreviews/page=1/id=900100/sortby=mostrecent/json" => Feed,
            var url when url.Contains("900500") => "<html>not json</html>",
            var url when url.StartsWith("/lookup") => """{"results":[]}""",
            _ => """{"feed":{}}"""
        };

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer) });
    }
}
