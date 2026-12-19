using System.Net;

namespace ReviewAnalysis.Infrastructure.Classification;

/// <summary>Foundry Local on an NVIDIA graphics card.</summary>
public sealed class FoundryEmbeddingService(HttpClient httpClient)
    : OpenAiEmbeddingService(httpClient, EmbeddingServer.Foundry, "qwen3-embedding-0.6b-cuda-gpu")
{
    // model.json was trained on the vectors of exactly this model.
    public override string? ModelVariant => null;

    // Foundry also lists models that are not loaded, so only a real request shows that it can answer.
    protected override async Task<bool> CheckAsync(CancellationToken cancellationToken)
    {
        await EmbedAsync(["test"], cancellationToken);
        return true;
    }

    // Foundry answers 400 as for a bad input, so only the message tells them apart.
    protected override bool IsModelMissing(HttpStatusCode status, string error) =>
        status == HttpStatusCode.BadRequest && error.Contains("is not loaded");
}
