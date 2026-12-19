using System.Security.Cryptography;
using System.Text.Json.Nodes;
using ReviewAnalysis.Domain;
using ReviewAnalysis.Infrastructure.Classification;

namespace ReviewAnalysis.Infrastructure.Tests.Classification;

public sealed class CategoryModelTests : IDisposable
{
    private readonly string _path = Path.GetTempFileName();

    public void Dispose() => File.Delete(_path);

    [Fact]
    public void Trained_model_contains_every_category_once() =>
        Assert.Equal(Enum.GetValues<Category>(), TestModel.Instance.Categories.Select(c => c.Category).Order());

    [Fact]
    public void Version_is_the_start_of_the_file_hash()
    {
        var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(TestModel.Path)));

        Assert.Equal(hash[..12], TestModel.Instance.Version, ignoreCase: true);
    }

    [Fact]
    public void Model_with_an_unknown_category_code_is_rejected() =>
        AssertRejected(categories => categories[0]!["kod"] = "X");

    [Fact]
    public void Model_with_a_missing_category_is_rejected() =>
        AssertRejected(categories => categories.RemoveAt(0));

    private void AssertRejected(Action<JsonArray> change)
    {
        var file = JsonNode.Parse(File.ReadAllText(TestModel.Path))!;
        change(file["konular"]!.AsArray());
        File.WriteAllText(_path, file.ToJsonString());

        Assert.Throws<InvalidDataException>(() => CategoryModel.Load(_path));
    }
}
