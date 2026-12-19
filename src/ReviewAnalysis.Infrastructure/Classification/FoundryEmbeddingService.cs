using System.Net;
using System.Net.Http.Json;
using Polly;
using ReviewAnalysis.Application.Abstractions;

namespace ReviewAnalysis.Infrastructure.Classification;

/// <summary>Gets embeddings from the model served by Foundry Local.</summary>
public sealed class FoundryEmbeddingService(HttpClient httpClient) : IEmbeddingService
{
    // model.json was trained on the vectors of exactly this model, so it is not configurable.
    private const string ModelName = "qwen3-embedding-0.6b-cuda-gpu";

    private static readonly TimeSpan AvailabilityTimeout = TimeSpan.FromSeconds(3);

    public async Task<IReadOnlyList<double[]>> EmbedAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(new EmbeddingRequest(ModelName, inputs), cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        var body = await response.Content.ReadFromJsonAsync<EmbeddingResponse>(cancellationToken);
        if (body?.Data is not { } data || data.Count != inputs.Count)
        {
            throw new InvalidDataException($"Foundry returned {body?.Data?.Count ?? 0} embeddings for {inputs.Count} inputs.");
        }

        return data.OrderBy(item => item.Index).Select(item => item.Embedding).ToList();
    }

    // Foundry also lists models that are not loaded, so only a real request shows that it can answer.
    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(AvailabilityTimeout);

        try
        {
            await EmbedAsync(["test"], timeoutSource.Token);
            return true;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    private async Task<HttpResponseMessage> SendAsync(EmbeddingRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await httpClient.PostAsJsonAsync("/v1/embeddings", request, cancellationToken);
        }
        // Connection refused, or the resilience handler gave up (timeout, open circuit breaker).
        catch (Exception exception) when (exception is HttpRequestException or ExecutionRejectedException)
        {
            throw new EmbeddingServiceUnavailableException("Foundry could not be reached.", exception);
        }
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var error = await response.Content.ReadAsStringAsync(cancellationToken);

        // Foundry is running but the model is not loaded. It answers 400 as for a bad input, so only the message tells them apart.
        if (response.StatusCode == HttpStatusCode.BadRequest && error.Contains("is not loaded"))
        {
            throw new EmbeddingServiceUnavailableException($"Foundry has not loaded the model '{ModelName}'.");
        }

        throw new HttpRequestException($"Foundry answered {(int)response.StatusCode}: {error}", null, response.StatusCode);
    }

    private sealed record EmbeddingRequest(string Model, IReadOnlyList<string> Input);

    private sealed record EmbeddingResponse(IReadOnlyList<EmbeddingItem>? Data);

    private sealed record EmbeddingItem(int Index, double[] Embedding);
}
