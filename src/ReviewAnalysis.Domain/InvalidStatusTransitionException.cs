namespace ReviewAnalysis.Domain;

public sealed class InvalidStatusTransitionException(ReviewStatus currentStatus, string action)
    : InvalidOperationException($"'{action}' is not allowed while the review is {currentStatus}.")
{
    public ReviewStatus CurrentStatus { get; } = currentStatus;

    public string Action { get; } = action;
}
