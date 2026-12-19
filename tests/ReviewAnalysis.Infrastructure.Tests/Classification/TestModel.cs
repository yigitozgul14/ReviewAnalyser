using ReviewAnalysis.Infrastructure.Classification;

namespace ReviewAnalysis.Infrastructure.Tests.Classification;

/// <summary>The real trained model, copied next to the tests from validation/veri.</summary>
internal static class TestModel
{
    public static string Path { get; } = System.IO.Path.Combine(AppContext.BaseDirectory, "model.json");

    public static CategoryModel Instance { get; } = CategoryModel.Load(Path);
}
