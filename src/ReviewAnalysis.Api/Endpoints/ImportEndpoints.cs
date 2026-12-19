using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http.HttpResults;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Application.Imports;

namespace ReviewAnalysis.Api.Endpoints;

/// <param name="App">The app's App Store link, or only its id.</param>
/// <param name="Country">Two-letter country code; every country's store has its own reviews.</param>
public sealed record AppStoreImportRequest(string? App, string? Country = "us");

public static partial class ImportEndpoints
{
    public static void MapImportEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/api/imports", ImportCsvAsync);
        routes.MapPost("/api/imports/app-store", ImportAppStoreAsync);
    }

    private static async Task<Ok<ImportResult>> ImportCsvAsync(
        IReviewSourceFactory sourceFactory, ImportReviewsHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(sourceFactory.CreateCsv(), cancellationToken));

    private static async Task<Results<Ok<AppStoreImportResult>, ValidationProblem, ProblemHttpResult>> ImportAppStoreAsync(
        AppStoreImportRequest request, ImportAppStoreReviewsHandler handler, CancellationToken cancellationToken)
    {
        var app = AppPattern().Match(request.App ?? "");
        if (!app.Success)
        {
            return Invalid("app", "Give the App Store link of the app, or its numeric id.");
        }

        if (request.Country is null || !CountryPattern().IsMatch(request.Country))
        {
            return Invalid("country", "Give a two-letter country code, for example 'us'.");
        }

        var (storeAppId, country) = (app.Groups["id"].Value, request.Country.ToLowerInvariant());
        try
        {
            return await handler.HandleAsync(storeAppId, country, cancellationToken) is { } result
                ? TypedResults.Ok(result)
                : TypedResults.Problem(
                    $"The App Store of '{country}' has no app with id {storeAppId}.", statusCode: StatusCodes.Status404NotFound);
        }
        catch (ReviewSourceUnavailableException exception)
        {
            return TypedResults.Problem(exception.Message, statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private static ValidationProblem Invalid(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });

    // "6755271085" or "https://apps.apple.com/tr/app/some-name/id6755271085?l=en"
    [GeneratedRegex(@"^\s*(https://apps\.apple\.com/\S*/id)?(?<id>[0-9]{1,15})([?#]\S*)?\s*$")]
    private static partial Regex AppPattern();

    [GeneratedRegex("^[a-zA-Z]{2}$")]
    private static partial Regex CountryPattern();
}
