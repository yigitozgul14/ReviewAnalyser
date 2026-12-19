using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Polly;
using ReviewAnalysis.Application.Abstractions;

namespace ReviewAnalysis.Infrastructure.ReviewSources;

/// <summary>Adapts Apple's public review feed to <see cref="IncomingReview"/>. Every country has its own reviews.</summary>
public sealed class AppStoreReviewSource(
    HttpClient httpClient,
    string storeAppId,
    string country,
    ILogger<AppStoreReviewSource> logger) : IReviewSource
{
    // Apple's limit: ten pages of 50 reviews.
    private const int MaxPages = 10;

    public async Task<ReviewSourceResult?> ReadAsync(CancellationToken cancellationToken)
    {
        // The feed contains neither the app's name nor its category, and it is also empty for apps that do not exist.
        var lookup = await GetAsync<LookupResponse>($"/lookup?id={storeAppId}&country={country}", cancellationToken);
        if (lookup?.Results is not [var app, ..])
        {
            return null;
        }

        var reviews = new List<IncomingReview>();
        var unreadable = 0;

        for (var page = 1; page <= MaxPages; page++)
        {
            var entries = await ReadPageAsync(page, cancellationToken);
            if (entries.Count == 0)
            {
                break;
            }

            foreach (var entry in entries)
            {
                if (ToIncomingReview(entry, app) is { } review)
                {
                    reviews.Add(review);
                }
                else
                {
                    logger.LogWarning("App Store review {StoreReviewId} could not be read", entry.Id?.Label);
                    unreadable++;
                }
            }
        }

        return new ReviewSourceResult(reviews, unreadable);
    }

    private async Task<IReadOnlyList<FeedEntry>> ReadPageAsync(int page, CancellationToken cancellationToken)
    {
        var response = await GetAsync<FeedResponse>(
            $"/{country}/rss/customerreviews/page={page}/id={storeAppId}/sortby=mostrecent/json", cancellationToken);

        // Apple converts the feed from XML: several reviews are an array, one review is an object, none is missing.
        return response?.Feed?.Entry switch
        {
            { ValueKind: JsonValueKind.Array } entries => entries.Deserialize<List<FeedEntry>>(JsonSerializerOptions.Web)!,
            { ValueKind: JsonValueKind.Object } entry => [entry.Deserialize<FeedEntry>(JsonSerializerOptions.Web)!],
            _ => []
        };
    }

    private async Task<T?> GetAsync<T>(string url, CancellationToken cancellationToken)
    {
        try
        {
            return await httpClient.GetFromJsonAsync<T>(url, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or ExecutionRejectedException or JsonException)
        {
            throw new ReviewSourceUnavailableException("The App Store did not answer properly.", exception);
        }
    }

    private IncomingReview? ToIncomingReview(FeedEntry entry, LookupApp app)
    {
        if (entry is not { Id.Label: { } id, Title.Label: { } title, Content.Label: { } content }
            || !int.TryParse(entry.Rating?.Label, NumberStyles.None, CultureInfo.InvariantCulture, out var rating)
            || !DateTimeOffset.TryParse(
                entry.Updated?.Label, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var reviewedAt))
        {
            return null;
        }

        return new IncomingReview(
            storeAppId, app.TrackName, app.PrimaryGenreName, id, rating, entry.Version?.Label,
            title, content, reviewedAt, country);
    }

    private sealed record LookupResponse(IReadOnlyList<LookupApp>? Results);

    private sealed record LookupApp(string TrackName, string PrimaryGenreName);

    private sealed record FeedResponse(Feed? Feed);

    private sealed record Feed(JsonElement? Entry);

    // The author is deliberately not read.
    private sealed record FeedEntry(
        FeedText? Id,
        FeedText? Title,
        FeedText? Content,
        FeedText? Updated,
        [property: JsonPropertyName("im:rating")] FeedText? Rating,
        [property: JsonPropertyName("im:version")] FeedText? Version);

    private sealed record FeedText(string? Label);
}
