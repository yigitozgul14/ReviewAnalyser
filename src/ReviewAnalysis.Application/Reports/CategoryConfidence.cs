using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Application.Reports;

public static class CategoryConfidence
{
    /// <summary>Categories the model recognised poorly in the validation (docs/TASARIM.md, section 2.1).</summary>
    public static bool IsLow(Category category) =>
        category is Category.DataSync or Category.AiQuality or Category.Ads;
}
