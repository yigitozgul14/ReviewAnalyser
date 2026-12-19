namespace ReviewAnalysis.Application.Abstractions;

public interface IEmbeddingService
{
    /// <summary>Returns one vector per input, in the order the inputs were given.</summary>
    Task<IReadOnlyList<double[]>> EmbedAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken);

    /// <summary>Tells whether embeddings can be produced right now.</summary>
    Task<bool> IsAvailableAsync(CancellationToken cancellationToken);
}
