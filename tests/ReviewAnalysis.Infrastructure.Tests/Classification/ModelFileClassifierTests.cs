using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Domain;
using ReviewAnalysis.Infrastructure.Classification;

namespace ReviewAnalysis.Infrastructure.Tests.Classification;

public class ModelFileClassifierTests
{
    private static readonly TrainedCategory Login = TestModel.Instance.Categories.Single(c => c.Category == Category.Login);
    private static readonly TrainedCategory Ads = TestModel.Instance.Categories.Single(c => c.Category == Category.Ads);

    [Fact]
    public async Task Results_keep_the_order_of_the_reviews()
    {
        // A vector equal to a category's own weights gives that category a high score.
        var classifier = CreateClassifier(EmbeddingPart(Login), EmbeddingPart(Ads));

        var results = await classifier.ClassifyAsync(
            [new ReviewText("First", "one"), new ReviewText("Second", "two")], CancellationToken.None);

        Assert.Equal(2, results.Count);
        Assert.Contains(Category.Login, results[0]);
        Assert.DoesNotContain(Category.Ads, results[0]);
        Assert.Contains(Category.Ads, results[1]);
    }

    [Fact]
    public async Task Vector_length_does_not_change_the_result()
    {
        var embedding = EmbeddingPart(Login);
        var classifier = CreateClassifier(embedding, embedding.Select(value => value * 100).ToArray());
        var review = new ReviewText("Title", "content");

        var results = await classifier.ClassifyAsync([review, review], CancellationToken.None);

        Assert.Equal(results[0], results[1]);
    }

    [Fact]
    public async Task Vector_from_a_different_embedding_model_is_rejected() =>
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateClassifier([1, 2, 3]).ClassifyAsync([new ReviewText("Title", "content")], CancellationToken.None));

    [Fact]
    public void Variant_of_the_embedding_model_is_part_of_the_version()
    {
        var trained = new ModelFileClassifier(TestModel.Instance, new FakeEmbeddingService());
        var variant = new ModelFileClassifier(TestModel.Instance, new FakeEmbeddingService { ModelVariant = "q8" });

        Assert.Equal(TestModel.Instance.Version, trained.ModelVersion);
        Assert.Equal($"{TestModel.Instance.Version}-q8", variant.ModelVersion);
    }

    private static ModelFileClassifier CreateClassifier(params double[][] embeddings) =>
        new(TestModel.Instance, new FakeEmbeddingService(embeddings));

    private static double[] EmbeddingPart(TrainedCategory category) =>
        category.Weights[..^TestModel.Instance.Categories.Count];
}
