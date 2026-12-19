using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReviewAnalysis.Application.Abstractions;

namespace ReviewAnalysis.Infrastructure.ReviewSources;

public sealed class ReviewSourceFactory(
    IHttpClientFactory httpClientFactory,
    IOptions<CsvReviewSourceOptions> csvOptions,
    ILoggerFactory loggerFactory) : IReviewSourceFactory
{
    public const string AppStoreClientName = "AppStore";

    public IReviewSource CreateCsv() =>
        new CsvReviewSource(csvOptions, loggerFactory.CreateLogger<CsvReviewSource>());

    public IReviewSource CreateAppStore(string storeAppId, string country) =>
        new AppStoreReviewSource(
            httpClientFactory.CreateClient(AppStoreClientName),
            storeAppId,
            country,
            loggerFactory.CreateLogger<AppStoreReviewSource>());
}
