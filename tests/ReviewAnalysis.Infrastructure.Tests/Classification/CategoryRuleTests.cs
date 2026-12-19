using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Infrastructure.Tests.Classification;

public class CategoryRuleTests
{
    [Theory]
    [InlineData(Category.Bug, "It CRASHES on every start.")]
    [InlineData(Category.Performance, "Opening a page takes forever.")]
    [InlineData(Category.Login, "I forgot my password.")]
    [InlineData(Category.Pricing, "I want a refund.")]
    [InlineData(Category.Usability, "The menus are confusing.")]
    [InlineData(Category.Support, "The help desk is closed.")]
    [InlineData(Category.DataSync, "My files do not sync.")]
    [InlineData(Category.AiQuality, "It gave me a wrong answer.")]
    [InlineData(Category.MissingFeature, "Please add a calendar.")]
    [InlineData(Category.Ads, "I see pop-ups all day.")]
    public void Rule_matches_only_its_own_category(Category expected, string text) =>
        Assert.Equal(expected, Assert.Single(TestModel.Instance.Categories, c => c.Rule.IsMatch(text)).Category);

    [Fact]
    public void Neutral_text_matches_no_rule() =>
        Assert.DoesNotContain(TestModel.Instance.Categories, c => c.Rule.IsMatch("I use it every morning."));
}
