namespace ReviewAnalysis.Infrastructure.Classification;

public sealed class EmbeddingOptions
{
    public const string SectionName = "Embedding";

    public EmbeddingServer Server { get; set; }

    public Uri? BaseUrl { get; set; }
}

public enum EmbeddingServer
{
    /// <summary>Runs in Docker on any computer and needs no graphics card.</summary>
    LlamaCpp,

    /// <summary>Runs on Windows and uses an NVIDIA graphics card.</summary>
    Foundry
}
