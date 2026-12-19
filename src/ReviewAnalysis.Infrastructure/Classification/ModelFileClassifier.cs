using System.Text;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Infrastructure.Classification;

/// <summary>
/// Embedding + keyword rules → one logistic regression per category → categories above the threshold.
/// The steps are fixed by the training (validation/olcum/6_son_model.py).
/// </summary>
public sealed class ModelFileClassifier(CategoryModel model, IEmbeddingService embeddingService) : ICategoryClassifier
{
    private const int MaxTextLength = 560;

    // Another variant can decide differently, so its results must not be mixed with the others in a report.
    public string ModelVersion => embeddingService.ModelVariant is { } variant ? $"{model.Version}-{variant}" : model.Version;

    public async Task<IReadOnlyList<IReadOnlyList<Category>>> ClassifyAsync(
        IReadOnlyList<ReviewText> reviews, CancellationToken cancellationToken)
    {
        var texts = reviews.Select(ToModelText).ToList();
        var embeddings = await embeddingService.EmbedAsync(
            texts.Select(text => model.Instruction + text).ToList(), cancellationToken);

        return texts.Zip(embeddings, Classify).ToList();
    }

    private IReadOnlyList<Category> Classify(string text, double[] embedding)
    {
        var features = CreateFeatures(text, embedding);

        return model.Categories
            .Where(category => Probability(category, features) > model.Threshold)
            .Select(category => category.Category)
            .ToList();
    }

    private double[] CreateFeatures(string text, double[] embedding)
    {
        var length = Math.Sqrt(embedding.Sum(value => value * value));
        var normalized = embedding.Select(value => value / length);
        var ruleFlags = model.Categories.Select(category => category.Rule.IsMatch(text) ? model.RuleWeight : 0);

        return [.. normalized, .. ruleFlags];
    }

    private static double Probability(TrainedCategory category, double[] features)
    {
        if (features.Length != category.Weights.Length)
        {
            throw new InvalidOperationException(
                $"The model expects {category.Weights.Length} features but got {features.Length}; the embedding model does not match model.json.");
        }

        var score = category.Bias;
        for (var i = 0; i < features.Length; i++)
        {
            score += category.Weights[i] * features[i];
        }

        return 1 / (1 + Math.Exp(-score));
    }

    // Prepares the text exactly like the training did: whitespace and line breaks become single spaces, then it is cut.
    private static string ToModelText(ReviewText review)
    {
        var words = $"{review.Title}. {review.Content}".Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var text = string.Join(' ', words);

        if (text.Length <= MaxTextLength)
        {
            return text;
        }

        // Python counts an emoji as one character, .NET as two. Counting runes cuts at the same place.
        var result = new StringBuilder();
        foreach (var rune in text.EnumerateRunes().Take(MaxTextLength))
        {
            result.Append(rune);
        }

        return result.ToString();
    }
}
