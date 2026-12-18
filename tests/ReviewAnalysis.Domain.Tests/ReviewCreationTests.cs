namespace ReviewAnalysis.Domain.Tests;

public class ReviewCreationTests
{
    [Fact]
    public void New_review_waits_for_classification()
    {
        var review = TestData.CreateReview();

        Assert.Equal(ReviewStatus.Pending, review.Status);
        Assert.Equal(0, review.AttemptCount);
        Assert.Empty(review.Categories);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void Rating_outside_one_to_five_is_rejected(int rating) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TestData.CreateReview(rating: rating));

    [Fact]
    public void Blank_content_is_rejected() =>
        Assert.Throws<ArgumentException>(() => TestData.CreateReview(content: " "));

    [Fact]
    public void Blank_version_is_stored_as_null() =>
        Assert.Null(TestData.CreateReview(version: " ").Version);

    [Fact]
    public void Review_date_is_stored_in_utc()
    {
        var review = TestData.CreateReview(reviewedAt: new DateTimeOffset(2026, 12, 5, 20, 0, 0, TimeSpan.FromHours(-7)));

        Assert.Equal(TimeSpan.Zero, review.ReviewedAt.Offset);
        Assert.Equal(new DateTime(2026, 12, 6, 3, 0, 0), review.ReviewedAt.DateTime);
    }
}
