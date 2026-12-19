namespace ReviewAnalysis.Application.Classification;

public enum ClassificationOutcome
{
    NothingPending,
    Classified,

    /// <summary>The batch could not be classified; trying again immediately would not help.</summary>
    Failed
}
