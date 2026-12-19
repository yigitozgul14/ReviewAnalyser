using System.Net;

namespace ReviewAnalysis.Infrastructure.Classification;

/// <summary>The llama.cpp server of compose.yaml, which runs the model on the processor.</summary>
public sealed class LlamaCppEmbeddingService(HttpClient httpClient)
    : OpenAiEmbeddingService(httpClient, EmbeddingServer.LlamaCpp, "qwen3-embedding-0.6b")
{
    // The same model with weights rounded to 8 bits. Its vectors differ a little from the ones used in the training:
    // F1 0.71 instead of 0.72 on the test reviews, with the same categories for 125 of 140.
    public override string ModelVariant => "q8";

    // A batch keeps the processor busy for seconds, so a real request could look like an outage.
    protected override async Task<bool> CheckAsync(CancellationToken cancellationToken)
    {
        using var response = await HttpClient.GetAsync("/health", cancellationToken);
        return response.IsSuccessStatusCode;
    }

    protected override bool IsModelMissing(HttpStatusCode status, string error) =>
        status == HttpStatusCode.ServiceUnavailable;
}
