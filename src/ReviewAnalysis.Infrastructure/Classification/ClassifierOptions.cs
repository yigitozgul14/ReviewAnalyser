namespace ReviewAnalysis.Infrastructure.Classification;

public sealed class ClassifierOptions
{
    public const string SectionName = "Classifier";

    public string ModelPath { get; set; } = "";
}
