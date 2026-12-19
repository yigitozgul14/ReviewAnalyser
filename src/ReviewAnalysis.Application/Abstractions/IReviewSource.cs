namespace ReviewAnalysis.Application.Abstractions;

public interface IReviewSource
{
    /// <summary>Returns null when the source does not know what was asked for, such as an app that does not exist.</summary>
    Task<ReviewSourceResult?> ReadAsync(CancellationToken cancellationToken);
}

/// <param name="UnreadableRowCount">Rows that could not be converted to an <see cref="IncomingReview"/>.</param>
public sealed record ReviewSourceResult(IReadOnlyList<IncomingReview> Reviews, int UnreadableRowCount);
