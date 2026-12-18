namespace ReviewAnalysis.Application.Imports;

/// <param name="Added">New reviews stored as pending.</param>
/// <param name="Skipped">Reviews that were already stored, or repeated in the source.</param>
/// <param name="Invalid">Rows that could not be read or contain unusable values.</param>
public sealed record ImportResult(int Added, int Skipped, int Invalid);
