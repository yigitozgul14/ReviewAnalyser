namespace ReviewAnalysis.Application.Abstractions;

/// <summary>The source could not be reached or did not answer properly.</summary>
public sealed class ReviewSourceUnavailableException(string message, Exception innerException)
    : Exception(message, innerException);
