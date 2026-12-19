using System.Net;
using System.Net.Http.Json;
using Polly;
using ReviewAnalysis.Application.Abstractions;

namespace ReviewAnalysis.Infrastructure.Classification;

/// <summary>Gets embeddings over the OpenAI protocol, which both supported servers speak.</summary>
public abstract class OpenAiEmbeddingService(HttpClient httpClient, EmbeddingServer server, string modelName) : IEmbeddingService
{
    private static readonly TimeSpan AvailabilityTimeout = TimeSpan.FromSeconds(3);

    public string ServerName => server.ToString();

    public abstract string? ModelVariant { get; }

    protected HttpClient HttpClient => httpClient;

    public async Task<IReadOnlyList<double[]>> EmbedAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(new EmbeddingRequest(modelName, inputs), cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        var body = await response.Content.ReadFromJsonAsync<EmbeddingResponse>(cancellationToken);
        if (body?.Data is not { } data || data.Count != inputs.Count)
        {
            throw new InvalidDataException($"{server} returned {body?.Data?.Count ?? 0} embeddings for {inputs.Count} inputs.");
        }

        return data.OrderBy(item => item.Index).Select(item => item.Embedding).ToList();
    }

    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(AvailabilityTimeout);

        try
        {
            return await CheckAsync(timeoutSource.Token);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>Asks the server whether it can answer; an exception means that it cannot.</summary>
    protected abstract Task<bool> CheckAsync(CancellationToken cancellationToken);

    /// <summary>Tells whether an error answer means that the server has no model yet, so the reviews are not to blame.</summary>
    protected abstract bool IsModelMissing(HttpStatusCode status, string error);

    private async Task<HttpResponseMessage> SendAsync(EmbeddingRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await httpClient.PostAsJsonAsync("/v1/embeddings", request, cancellationToken);
        }
        // Connection refused, or the resilience handler gave up (timeout, open circuit breaker).
        catch (Exception exception) when (exception is HttpRequestException or ExecutionRejectedException)
        {
            throw new EmbeddingServiceUnavailableException($"{server} could not be reached.", exception);
        }
    }

    private async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var error = await response.Content.ReadAsStringAsync(cancellationToken);
        if (IsModelMissing(response.StatusCode, error))
        {
            throw new EmbeddingServiceUnavailableException($"{server} has not loaded the model.");
        }

        throw new HttpRequestException($"{server} answered {(int)response.StatusCode}: {error}", null, response.StatusCode);
    }

    private sealed record EmbeddingRequest(string Model, IReadOnlyList<string> Input);

    private sealed record EmbeddingResponse(IReadOnlyList<EmbeddingItem>? Data);

    private sealed record EmbeddingItem(int Index, double[] Embedding);
}
