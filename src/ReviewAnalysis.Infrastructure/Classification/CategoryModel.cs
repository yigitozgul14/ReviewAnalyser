using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Infrastructure.Classification;

/// <summary>The trained model read from model.json.</summary>
public sealed class CategoryModel
{
    // The letter codes exist only in model.json; the rest of the application uses the Category enum.
    private static readonly Dictionary<string, Category> CategoriesByCode = new()
    {
        ["H"] = Category.Bug,
        ["Y"] = Category.Performance,
        ["G"] = Category.Login,
        ["U"] = Category.Pricing,
        ["A"] = Category.Usability,
        ["D"] = Category.Support,
        ["V"] = Category.DataSync,
        ["I"] = Category.AiQuality,
        ["O"] = Category.MissingFeature,
        ["R"] = Category.Ads
    };

    private CategoryModel(string version, ModelFile file)
    {
        Version = version;
        Instruction = file.Instruction;
        RuleWeight = file.RuleWeight;
        Threshold = file.Threshold;
        Categories = file.Categories
            .Select(category => new TrainedCategory(
                CategoriesByCode[category.Code],
                new Regex(category.Rule, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
                category.Weights,
                category.Bias))
            .ToList();
    }

    /// <summary>The first 12 characters of the file's SHA256 hash.</summary>
    public string Version { get; }

    /// <summary>Put before every review text; the model was trained on embeddings made with it.</summary>
    public string Instruction { get; }

    public double RuleWeight { get; }

    public double Threshold { get; }

    public IReadOnlyList<TrainedCategory> Categories { get; }

    public static CategoryModel Load(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var file = JsonSerializer.Deserialize<ModelFile>(bytes)
            ?? throw new InvalidDataException($"Model file '{path}' is empty.");

        var codes = file.Categories.Select(category => category.Code).ToList();
        if (!codes.Order().SequenceEqual(CategoriesByCode.Keys.Order()))
        {
            throw new InvalidDataException(
                $"Model file '{path}' has categories [{string.Join(", ", codes)}], expected [{string.Join(", ", CategoriesByCode.Keys)}].");
        }

        return new CategoryModel(Convert.ToHexStringLower(SHA256.HashData(bytes))[..12], file);
    }

    // model.json is written by the Python training script, so its keys are Turkish.
    private sealed record ModelFile(
        [property: JsonPropertyName("talimat"), JsonRequired] string Instruction,
        [property: JsonPropertyName("kuralAgirligi"), JsonRequired] double RuleWeight,
        [property: JsonPropertyName("esik"), JsonRequired] double Threshold,
        [property: JsonPropertyName("konular"), JsonRequired] IReadOnlyList<ModelFileCategory> Categories);

    private sealed record ModelFileCategory(
        [property: JsonPropertyName("kod"), JsonRequired] string Code,
        [property: JsonPropertyName("kural"), JsonRequired] string Rule,
        [property: JsonPropertyName("agirliklar"), JsonRequired] double[] Weights,
        [property: JsonPropertyName("sabit"), JsonRequired] double Bias);
}

/// <param name="Rule">Keywords that hint at the category.</param>
/// <param name="Weights">One weight per embedding number, followed by one per category rule.</param>
public sealed record TrainedCategory(Category Category, Regex Rule, double[] Weights, double Bias);
