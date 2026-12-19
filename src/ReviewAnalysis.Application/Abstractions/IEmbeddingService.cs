namespace ReviewAnalysis.Application.Abstractions;

public interface IEmbeddingService
{
    /// <summary>The program that serves the model.</summary>
    string ServerName { get; }

    /// <summary>Names the variant of the embedding model; null for the one the classifier was trained with.</summary>
    string? ModelVariant { get; }

    /// <summary>Returns one vector per input, in the order the inputs were given.</summary>
    Task<IReadOnlyList<double[]>> EmbedAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken);

    /// <summary>Tells whether embeddings can be produced right now.</summary>
    Task<bool> IsAvailableAsync(CancellationToken cancellationToken);
}
