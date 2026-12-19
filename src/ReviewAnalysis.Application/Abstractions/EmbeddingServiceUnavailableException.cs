namespace ReviewAnalysis.Application.Abstractions;

/// <summary>The embedding service cannot answer at all, so the failure says nothing about the reviews.</summary>
public sealed class EmbeddingServiceUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
