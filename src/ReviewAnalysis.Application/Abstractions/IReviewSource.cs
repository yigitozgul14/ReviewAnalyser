namespace ReviewAnalysis.Application.Abstractions;

public interface IReviewSource
{
    Task<ReviewSourceResult> ReadAsync(CancellationToken cancellationToken);
}

/// <param name="UnreadableRowCount">Rows that could not be converted to an <see cref="IncomingReview"/>.</param>
public sealed record ReviewSourceResult(IReadOnlyList<IncomingReview> Reviews, int UnreadableRowCount);
