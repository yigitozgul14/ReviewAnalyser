namespace ReviewAnalysis.Application.Abstractions;

/// <summary>Wakes the classification worker. It carries no work: what to do is always read from the database.</summary>
public interface IClassificationSignal
{
    void Notify();

    /// <summary>Returns when a signal arrives or the timeout passes, whichever is first.</summary>
    Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken);
}
