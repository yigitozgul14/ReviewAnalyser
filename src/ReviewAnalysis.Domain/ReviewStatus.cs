namespace ReviewAnalysis.Domain;

public enum ReviewStatus
{
    /// <summary>Waiting for classification. Pending rows are the work queue.</summary>
    Pending,

    /// <summary>Classified, possibly with no category at all.</summary>
    Classified,

    /// <summary>Every classification attempt failed.</summary>
    Failed
}
