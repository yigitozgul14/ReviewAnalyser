namespace ReviewAnalysis.Infrastructure.ReviewSources;

public sealed class CsvReviewSourceOptions
{
    public const string SectionName = "CsvReviewSource";

    public string Path { get; set; } = "";
}
