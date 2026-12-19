using System.Net;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Infrastructure.Classification;

namespace ReviewAnalysis.Infrastructure.Tests.Classification;

public class EmbeddingServiceTests
{
    [Fact]
    public async Task Embeddings_are_returned_in_the_order_of_the_inputs()
    {
        var service = CreateFoundry(HttpStatusCode.OK,
            """{"data":[{"index":1,"embedding":[3,4]},{"index":0,"embedding":[1,2]}]}""");

        var embeddings = await service.EmbedAsync(["first", "second"], CancellationToken.None);

        Assert.Equal([[1, 2], [3, 4]], embeddings);
    }

    [Fact]
    public async Task Missing_embedding_is_an_error()
    {
        var service = CreateFoundry(HttpStatusCode.OK, """{"data":[{"index":0,"embedding":[1,2]}]}""");

        await Assert.ThrowsAsync<InvalidDataException>(() => service.EmbedAsync(["first", "second"], CancellationToken.None));
    }

    [Fact]
    public async Task Refused_connection_means_unavailable()
    {
        var service = CreateFoundry(() => throw new HttpRequestException("refused"));

        await Assert.ThrowsAsync<EmbeddingServiceUnavailableException>(() => service.EmbedAsync(["text"], CancellationToken.None));
    }

    // Both messages are real answers of Foundry Local 0.10.2; both come with status 400.
    [Fact]
    public async Task Model_that_is_not_loaded_means_unavailable()
    {
        var service = CreateFoundry(HttpStatusCode.BadRequest,
            """{"error":{"message":"Failed to handle OpenAI embeddings: Model \u0027qwen3-embedding-0.6b-cuda-gpu\u0027 is not loaded. Please load the model before getting an EmbeddingsClient.","type":"invalid_request_error","code":null}}""");

        await Assert.ThrowsAsync<EmbeddingServiceUnavailableException>(() => service.EmbedAsync(["text"], CancellationToken.None));
    }

    [Fact]
    public async Task Rejected_input_is_not_reported_as_unavailable()
    {
        var service = CreateFoundry(HttpStatusCode.BadRequest,
            """{"error":{"message":"Failed to handle OpenAI embeddings: Embedding input at index 0 is null, empty, or whitespace-only.","type":"invalid_request_error","code":null}}""");

        await Assert.ThrowsAsync<HttpRequestException>(() => service.EmbedAsync([""], CancellationToken.None));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"data":[{"index":0,"embedding":[1,2]}]}""", true)]
    [InlineData(HttpStatusCode.BadRequest, """{"error":{"message":"Model is not loaded."}}""", false)]
    public async Task Service_is_available_only_if_it_can_embed(HttpStatusCode status, string body, bool expected) =>
        Assert.Equal(expected, await CreateFoundry(status, body).IsAvailableAsync(CancellationToken.None));

    [Fact]
    public async Task Llama_server_that_is_still_loading_means_unavailable()
    {
        var service = new LlamaCppEmbeddingService(CreateClient(_ => Respond(HttpStatusCode.ServiceUnavailable,
            """{"error":{"message":"Loading model","type":"unavailable_error","code":503}}""")));

        await Assert.ThrowsAsync<EmbeddingServiceUnavailableException>(() => service.EmbedAsync(["text"], CancellationToken.None));
        Assert.False(await service.IsAvailableAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Llama_server_is_checked_without_calculating_an_embedding()
    {
        var service = new LlamaCppEmbeddingService(CreateClient(request =>
            Respond(request.RequestUri!.AbsolutePath == "/health" ? HttpStatusCode.OK : HttpStatusCode.InternalServerError, "{}")));

        Assert.True(await service.IsAvailableAsync(CancellationToken.None));
    }

    private static FoundryEmbeddingService CreateFoundry(HttpStatusCode status, string body) =>
        CreateFoundry(() => Respond(status, body));

    private static FoundryEmbeddingService CreateFoundry(Func<HttpResponseMessage> respond) =>
        new(CreateClient(_ => respond()));

    private static HttpClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> respond) =>
        new(new StubHandler(respond)) { BaseAddress = new Uri("http://localhost") };

    private static HttpResponseMessage Respond(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, null, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
