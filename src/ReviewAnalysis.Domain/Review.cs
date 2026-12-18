namespace ReviewAnalysis.Domain;

/// <summary>A store review and its classification state.</summary>
public sealed class Review
{
    public const int MaxAttempts = 5;

    private readonly List<ReviewCategory> _categories = [];

    public Review(
        App app,
        string storeReviewId,
        int rating,
        string? version,
        string title,
        string content,
        DateTimeOffset reviewedAt,
        string country)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentException.ThrowIfNullOrWhiteSpace(storeReviewId);
        ArgumentOutOfRangeException.ThrowIfLessThan(rating, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rating, 5);
        ArgumentNullException.ThrowIfNull(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(country);

        App = app;
        StoreReviewId = storeReviewId;
        Rating = rating;
        Version = string.IsNullOrWhiteSpace(version) ? null : version;
        Title = title;
        Content = content;
        ReviewedAt = reviewedAt.ToUniversalTime();
        Country = country;
        Status = ReviewStatus.Pending;
    }

    // EF Core cannot pass a navigation (App) to a constructor, so it creates the object here and fills the properties.
    private Review()
    {
        App = null!;
        StoreReviewId = null!;
        Title = null!;
        Content = null!;
        Country = null!;
    }

    public int Id { get; private set; }

    public int AppId { get; private set; }

    public App App { get; private set; }

    /// <summary>The store's own identifier; unique, so the same review is never imported twice.</summary>
    public string StoreReviewId { get; private set; }

    public int Rating { get; private set; }

    /// <summary>The app version the review was written for; null when the store did not provide it.</summary>
    public string? Version { get; private set; }

    public string Title { get; private set; }

    public string Content { get; private set; }

    public DateTimeOffset ReviewedAt { get; private set; }

    public string Country { get; private set; }

    public ReviewStatus Status { get; private set; }

    /// <summary>The version of the model that produced the current categories.</summary>
    public string? ModelVersion { get; private set; }

    public DateTimeOffset? ClassifiedAt { get; private set; }

    /// <summary>Failed attempts since the review last became pending.</summary>
    public int AttemptCount { get; private set; }

    public string? LastError { get; private set; }

    public IReadOnlyCollection<ReviewCategory> Categories => _categories.AsReadOnly();

    /// <summary>Pending → Classified. An empty category list is valid: the review reports no known problem.</summary>
    public void Classify(IEnumerable<Category> categories, string modelVersion, DateTimeOffset classifiedAt)
    {
        ArgumentNullException.ThrowIfNull(categories);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelVersion);
        EnsureStatus(Status is ReviewStatus.Pending, nameof(Classify));

        _categories.AddRange(categories.Distinct().Select(category => new ReviewCategory(category)));
        ModelVersion = modelVersion;
        ClassifiedAt = classifiedAt.ToUniversalTime();
        LastError = null;
        Status = ReviewStatus.Classified;
    }

    /// <summary>
    /// Pending → Pending, or Failed once <see cref="MaxAttempts"/> is reached.
    /// Must not be called when the embedding service is unreachable: that is not the review's failure.
    /// </summary>
    public void RecordFailure(string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        EnsureStatus(Status is ReviewStatus.Pending, nameof(RecordFailure));

        AttemptCount++;
        LastError = error;

        if (AttemptCount >= MaxAttempts)
        {
            Status = ReviewStatus.Failed;
        }
    }

    /// <summary>Classified or Failed → Pending. Clears the previous result and restores all attempts.</summary>
    public void ResetForReclassification()
    {
        EnsureStatus(Status is ReviewStatus.Classified or ReviewStatus.Failed, nameof(ResetForReclassification));

        _categories.Clear();
        ModelVersion = null;
        ClassifiedAt = null;
        AttemptCount = 0;
        LastError = null;
        Status = ReviewStatus.Pending;
    }

    private void EnsureStatus(bool isAllowed, string action)
    {
        if (!isAllowed)
        {
            throw new InvalidStatusTransitionException(Status, action);
        }
    }
}
