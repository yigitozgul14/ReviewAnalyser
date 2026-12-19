using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Application.Abstractions;

public interface ICategoryClassifier
{
    /// <summary>Identifies the model, so that results of an older one can be found and redone.</summary>
    string ModelVersion { get; }

    /// <summary>Returns the categories of each review, in the order the reviews were given.</summary>
    Task<IReadOnlyList<IReadOnlyList<Category>>> ClassifyAsync(
        IReadOnlyList<ReviewText> reviews, CancellationToken cancellationToken);
}

public sealed record ReviewText(string Title, string Content);
