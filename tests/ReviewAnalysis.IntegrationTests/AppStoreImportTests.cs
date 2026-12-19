using System.Net;
using System.Net.Http.Json;
using System.Text;
using ReviewAnalysis.Application.Imports;
using ReviewAnalysis.Application.Reports;

namespace ReviewAnalysis.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class AppStoreImportTests(ApiFactory factory) : IDisposable
{
    private readonly HttpClient _client = factory.CreateClient();

    public void Dispose() => _client.Dispose();

    [Fact]
    public async Task App_is_imported_from_its_link_and_can_be_looked_up_with_the_returned_id()
    {
        var first = await ImportAsync("""{"app":"https://apps.apple.com/us/app/store-app/id900100"}""");
        var second = await ImportAsync("""{"app":"900100","country":"US"}""");

        Assert.Equal((2, 0, 0), (first!.Added, first.Skipped, first.Invalid));
        Assert.Equal(new AppStoreImportResult(first.AppId, Added: 0, Skipped: 2, Invalid: 0), second);

        var reviews = await _client.GetAsync<ReviewPage>($"/api/apps/{first.AppId}/reviews");
        Assert.Equal(["Nice", "Crash"], reviews.Items.Select(review => review.Title));
    }

    [Theory]
    [InlineData("""{"app":"https://example.com/app/id900100"}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"app":"My App"}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"app":"900100","country":"usa"}""", HttpStatusCode.BadRequest)]
    [InlineData("""{}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"app":"900100","country":null}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"app":"900999"}""", HttpStatusCode.NotFound)]
    [InlineData("""{"app":"900500"}""", HttpStatusCode.BadGateway)]
    public async Task Request_that_cannot_be_fulfilled_is_answered_with_problem_details(string body, HttpStatusCode expected)
    {
        using var response = await PostAsync(body);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private async Task<AppStoreImportResult?> ImportAsync(string body)
    {
        using var response = await PostAsync(body);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AppStoreImportResult>();
    }

    private Task<HttpResponseMessage> PostAsync(string body) =>
        _client.PostAsync("/api/imports/app-store", new StringContent(body, Encoding.UTF8, "application/json"));
}
