namespace ReviewAnalysis.Domain;

/// <summary>The ten fixed problem categories the classifier was trained on.</summary>
public enum Category
{
    Bug,
    Performance,
    Login,
    Pricing,
    Usability,
    Support,
    DataSync,
    AiQuality,
    MissingFeature,
    Ads
}
