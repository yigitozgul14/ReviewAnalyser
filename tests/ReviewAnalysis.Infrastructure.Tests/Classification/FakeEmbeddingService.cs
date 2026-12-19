using ReviewAnalysis.Application.Abstractions;

namespace ReviewAnalysis.Infrastructure.Tests.Classification;

/// <summary>Returns prepared vectors, so no GPU is needed, and remembers what it was asked for.</summary>
internal sealed class FakeEmbeddingService(params double[][] embeddings) : IEmbeddingService
{
    public string ServerName => "Fake";

    public string? ModelVariant { get; init; }

    public IReadOnlyList<string> Inputs { get; private set; } = [];

    public Task<IReadOnlyList<double[]>> EmbedAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken)
    {
        Inputs = inputs;
        return Task.FromResult<IReadOnlyList<double[]>>(embeddings);
    }

    public Task<bool> IsAvailableAsync(CancellationToken cancellationToken) => Task.FromResult(true);
}
