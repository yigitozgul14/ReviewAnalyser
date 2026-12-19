namespace ReviewAnalysis.Application.Abstractions;

/// <summary>Creates the review source an import needs. The App Store source depends on what the user asked for.</summary>
public interface IReviewSourceFactory
{
    IReviewSource CreateCsv();

    IReviewSource CreateAppStore(string storeAppId, string country);
}
