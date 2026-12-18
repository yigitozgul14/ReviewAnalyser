namespace ReviewAnalysis.Domain.Tests;

public class ReviewStatusTransitionTests
{
    private const string ModelVersion = "0123456789ab";
    private static readonly DateTimeOffset ClassifiedAt = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Classify_stores_the_result_and_moves_to_classified()
    {
        var review = ReviewIn(ReviewStatus.Pending);

        review.Classify([Category.Bug, Category.Login], ModelVersion, ClassifiedAt);

        Assert.Equal(ReviewStatus.Classified, review.Status);
        Assert.Equal([Category.Bug, Category.Login], review.Categories.Select(c => c.Category));
        Assert.Equal(ModelVersion, review.ModelVersion);
        Assert.Equal(ClassifiedAt, review.ClassifiedAt);
    }

    [Fact]
    public void Classify_accepts_a_review_without_any_category()
    {
        var review = ReviewIn(ReviewStatus.Pending);

        review.Classify([], ModelVersion, ClassifiedAt);

        Assert.Equal(ReviewStatus.Classified, review.Status);
        Assert.Empty(review.Categories);
    }

    [Fact]
    public void Classify_stores_a_repeated_category_once()
    {
        var review = ReviewIn(ReviewStatus.Pending);

        review.Classify([Category.Ads, Category.Ads], ModelVersion, ClassifiedAt);

        Assert.Equal(Category.Ads, Assert.Single(review.Categories).Category);
    }

    [Fact]
    public void Classify_clears_the_error_of_an_earlier_attempt()
    {
        var review = ReviewIn(ReviewStatus.Pending);
        review.RecordFailure("invalid response");

        review.Classify([Category.Bug], ModelVersion, ClassifiedAt);

        Assert.Null(review.LastError);
    }

    [Fact]
    public void RecordFailure_keeps_the_review_pending_while_attempts_remain()
    {
        var review = ReviewIn(ReviewStatus.Pending);

        FailTimes(review, Review.MaxAttempts - 1);

        Assert.Equal(ReviewStatus.Pending, review.Status);
        Assert.Equal(Review.MaxAttempts - 1, review.AttemptCount);
        Assert.Equal("invalid response", review.LastError);
    }

    [Fact]
    public void RecordFailure_moves_to_failed_on_the_last_attempt()
    {
        var review = ReviewIn(ReviewStatus.Pending);

        FailTimes(review, Review.MaxAttempts);

        Assert.Equal(ReviewStatus.Failed, review.Status);
        Assert.Equal(Review.MaxAttempts, review.AttemptCount);
    }

    [Theory]
    [InlineData(ReviewStatus.Classified)]
    [InlineData(ReviewStatus.Failed)]
    public void ResetForReclassification_returns_to_a_clean_pending_state(ReviewStatus status)
    {
        var review = ReviewIn(status);

        review.ResetForReclassification();

        Assert.Equal(ReviewStatus.Pending, review.Status);
        Assert.Empty(review.Categories);
        Assert.Null(review.ModelVersion);
        Assert.Null(review.ClassifiedAt);
        Assert.Equal(0, review.AttemptCount);
        Assert.Null(review.LastError);
    }

    [Theory]
    [InlineData(ReviewStatus.Classified)]
    [InlineData(ReviewStatus.Failed)]
    public void Classify_is_rejected_unless_pending(ReviewStatus status) =>
        AssertRejected(status, nameof(Review.Classify), r => r.Classify([Category.Bug], ModelVersion, ClassifiedAt));

    [Theory]
    [InlineData(ReviewStatus.Classified)]
    [InlineData(ReviewStatus.Failed)]
    public void RecordFailure_is_rejected_unless_pending(ReviewStatus status) =>
        AssertRejected(status, nameof(Review.RecordFailure), r => r.RecordFailure("invalid response"));

    [Fact]
    public void ResetForReclassification_is_rejected_while_pending() =>
        AssertRejected(ReviewStatus.Pending, nameof(Review.ResetForReclassification), r => r.ResetForReclassification());

    private static void AssertRejected(ReviewStatus status, string action, Action<Review> act)
    {
        var review = ReviewIn(status);

        var exception = Assert.Throws<InvalidStatusTransitionException>(() => act(review));

        Assert.Equal(status, exception.CurrentStatus);
        Assert.Equal(action, exception.Action);
        Assert.Equal(status, review.Status);
    }

    // Reaches each state through the public methods, the same way the application does.
    private static Review ReviewIn(ReviewStatus status)
    {
        var review = TestData.CreateReview();

        switch (status)
        {
            case ReviewStatus.Classified:
                review.Classify([Category.Bug], ModelVersion, ClassifiedAt);
                break;
            case ReviewStatus.Failed:
                FailTimes(review, Review.MaxAttempts);
                break;
        }

        return review;
    }

    private static void FailTimes(Review review, int count)
    {
        for (var i = 0; i < count; i++)
        {
            review.RecordFailure("invalid response");
        }
    }
}
