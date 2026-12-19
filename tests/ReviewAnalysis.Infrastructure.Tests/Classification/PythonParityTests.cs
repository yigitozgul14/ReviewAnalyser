using System.Text.Json;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Domain;
using ReviewAnalysis.Infrastructure.Classification;

namespace ReviewAnalysis.Infrastructure.Tests.Classification;

/// <summary>Compares .NET with the Python results stored by ParityFixture/generate.py.</summary>
public class PythonParityTests
{
    // Written out from docs/TASARIM.md, so a wrong mapping in CategoryModel is caught as well.
    private static readonly Dictionary<string, Category> CategoriesByCode = new()
    {
        ["H"] = Category.Bug, ["Y"] = Category.Performance, ["G"] = Category.Login, ["U"] = Category.Pricing,
        ["A"] = Category.Usability, ["D"] = Category.Support, ["V"] = Category.DataSync, ["I"] = Category.AiQuality,
        ["O"] = Category.MissingFeature, ["R"] = Category.Ads
    };

    private static readonly Dictionary<string, ParityCase> Cases = LoadCases();

    public static TheoryData<string> Titles => new(Cases.Keys);

    [Fact]
    public void Every_category_is_assigned_at_least_once() =>
        Assert.Equal(CategoriesByCode.Keys.Order(), Cases.Values.SelectMany(c => c.CategoryCodes).Distinct().Order());

    [Theory]
    [MemberData(nameof(Titles))]
    public async Task Model_input_is_the_same(string title)
    {
        var embeddingService = new FakeEmbeddingService(Cases[title].Embedding);

        await ClassifyAsync(Cases[title], embeddingService);

        Assert.Equal(Cases[title].ModelInput, Assert.Single(embeddingService.Inputs));
    }

    [Theory]
    [MemberData(nameof(Titles))]
    public void Matching_rules_are_the_same(string title)
    {
        var text = Cases[title].ModelInput[TestModel.Instance.Instruction.Length..];

        var matching = TestModel.Instance.Categories.Where(c => c.Rule.IsMatch(text)).Select(c => c.Category);

        Assert.Equal(Cases[title].RuleCodes.Select(code => CategoriesByCode[code]), matching);
    }

    [Theory]
    [MemberData(nameof(Titles))]
    public async Task Assigned_categories_are_the_same(string title)
    {
        var categories = await ClassifyAsync(Cases[title], new FakeEmbeddingService(Cases[title].Embedding));

        Assert.Equal(Cases[title].CategoryCodes.Select(code => CategoriesByCode[code]), categories);
    }

    private static async Task<IReadOnlyList<Category>> ClassifyAsync(ParityCase parityCase, IEmbeddingService embeddingService)
    {
        var classifier = new ModelFileClassifier(TestModel.Instance, embeddingService);

        return Assert.Single(await classifier.ClassifyAsync(
            [new ReviewText(parityCase.Title, parityCase.Content)], CancellationToken.None));
    }

    private static Dictionary<string, ParityCase> LoadCases()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ParityFixture", "parity.json"));
        return JsonSerializer.Deserialize<List<ParityCase>>(json, JsonSerializerOptions.Web)!.ToDictionary(c => c.Title);
    }

    private sealed record ParityCase(
        string Title, string Content, string ModelInput, string[] RuleCodes, string[] CategoryCodes, double[] Embedding);
}
