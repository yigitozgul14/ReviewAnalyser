using System.Net;

namespace ReviewAnalysis.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ApiStartupTests(ApiFactory factory)
{
    [Fact]
    public async Task Web_page_is_served_at_the_root()
    {
        using var client = factory.CreateClient();

        var page = await client.GetStringAsync("/");

        Assert.Contains("<title>ReviewAnalyser</title>", page);
    }

    [Fact]
    public async Task Unknown_route_returns_not_found_as_problem_details()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
