using Microsoft.EntityFrameworkCore;
using ReviewAnalysis.Application.Abstractions;

namespace ReviewAnalysis.Application.Imports;

/// <param name="AppId">The id used by the report endpoints; null if the app has no reviews in this country.</param>
public sealed record AppStoreImportResult(int? AppId, int Added, int Skipped, int Invalid);

public sealed class ImportAppStoreReviewsHandler(
    IReviewSourceFactory sourceFactory, ImportReviewsHandler importReviews, IAppDbContext context)
{
    /// <summary>Returns null when the App Store of this country does not have the app.</summary>
    public async Task<AppStoreImportResult?> HandleAsync(
        string storeAppId, string country, CancellationToken cancellationToken)
    {
        var source = sourceFactory.CreateAppStore(storeAppId, country);
        var result = await importReviews.HandleAsync(source, cancellationToken);
        if (result is null)
        {
            return null;
        }

        var appId = await context.Apps
            .Where(app => app.StoreAppId == storeAppId)
            .Select(app => (int?)app.Id)
            .SingleOrDefaultAsync(cancellationToken);

        return new AppStoreImportResult(appId, result.Added, result.Skipped, result.Invalid);
    }
}
