using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;
using CsvHelper.Configuration.Attributes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReviewAnalysis.Application.Abstractions;

namespace ReviewAnalysis.Infrastructure.ReviewSources;

/// <summary>Adapts the dataset's CSV file to <see cref="IncomingReview"/>.</summary>
public sealed class CsvReviewSource(
    IOptions<CsvReviewSourceOptions> options,
    ILogger<CsvReviewSource> logger) : IReviewSource
{
    public async Task<ReviewSourceResult?> ReadAsync(CancellationToken cancellationToken)
    {
        var reviews = new List<IncomingReview>();
        var unreadable = 0;
        var isMalformed = false;

        var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            // By default both stop the whole import; here only the affected row is rejected.
            BadDataFound = _ => isMalformed = true,
            MissingFieldFound = null
        };

        using var reader = new StreamReader(options.Value.Path);
        using var csv = new CsvReader(reader, configuration);

        await csv.ReadAsync();
        csv.ReadHeader();
        csv.ValidateHeader<CsvRow>();

        while (await csv.ReadAsync())
        {
            cancellationToken.ThrowIfCancellationRequested();

            var review = ToIncomingReview(csv.GetRecord<CsvRow>());
            if (review is null || isMalformed)
            {
                logger.LogWarning("CSV row {Row} could not be read", csv.Parser.Row);
                unreadable++;
            }
            else
            {
                reviews.Add(review);
            }

            isMalformed = false;
        }

        return new ReviewSourceResult(reviews, unreadable);
    }

    private static IncomingReview? ToIncomingReview(CsvRow row)
    {
        if (row is not
            {
                AppId: not null, AppName: not null, Category: not null, ReviewId: not null,
                Title: not null, Content: not null, Country: not null
            }
            || !int.TryParse(row.Rating, NumberStyles.None, CultureInfo.InvariantCulture, out var rating)
            || !DateTimeOffset.TryParse(
                row.UpdatedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var reviewedAt))
        {
            return null;
        }

        return new IncomingReview(
            row.AppId, row.AppName, row.Category, row.ReviewId, rating, row.Version,
            row.Title, row.Content, reviewedAt, row.Country);
    }

    // Only the columns we use. The dataset's author column is deliberately not read.
    private sealed class CsvRow
    {
        [Name("appId")] public string? AppId { get; set; }
        [Name("appName")] public string? AppName { get; set; }
        [Name("category")] public string? Category { get; set; }
        [Name("reviewId")] public string? ReviewId { get; set; }
        [Name("rating")] public string? Rating { get; set; }
        [Name("version")] public string? Version { get; set; }
        [Name("title")] public string? Title { get; set; }
        [Name("content")] public string? Content { get; set; }
        [Name("updatedAt")] public string? UpdatedAt { get; set; }
        [Name("country")] public string? Country { get; set; }
    }
}
