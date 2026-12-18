namespace ReviewAnalysis.Domain;

/// <summary>One category assigned to one review. Only <see cref="Review.Classify"/> creates it.</summary>
public sealed class ReviewCategory
{
    internal ReviewCategory(Category category)
    {
        Category = category;
    }

    public int ReviewId { get; private set; }

    public Category Category { get; private set; }
}
