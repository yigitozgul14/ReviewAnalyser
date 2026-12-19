using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using ReviewAnalysis.Application.Reports;
using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Api.Endpoints;

public static class AppEndpoints
{
    public static void MapAppEndpoints(this IEndpointRouteBuilder routes)
    {
        var apps = routes.MapGroup("/api/apps");

        apps.MapGet("/", ListAppsAsync);
        apps.MapGet("/{id:int}/report", GetReportAsync);
        apps.MapGet("/{id:int}/versions/compare", CompareVersionsAsync);
        apps.MapGet("/{id:int}/reviews", ListReviewsAsync);
    }

    private static async Task<Ok<IReadOnlyList<AppListItem>>> ListAppsAsync(
        ListAppsHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(cancellationToken));

    private static async Task<Results<Ok<AppReport>, ProblemHttpResult>> GetReportAsync(
        int id, string? version, DateOnly? from, DateOnly? to,
        GetAppReportHandler handler, CancellationToken cancellationToken,
        [Range(1, 5)] int maxRating = ReportDefaults.MaxRating) =>
        await handler.HandleAsync(new GetAppReportQuery(id, version, from, to, maxRating), cancellationToken) is { } report
            ? TypedResults.Ok(report)
            : AppNotFound(id);

    private static async Task<Results<Ok<VersionComparison>, ProblemHttpResult>> CompareVersionsAsync(
        int id, string from, string to,
        CompareVersionsHandler handler, CancellationToken cancellationToken,
        [Range(1, 5)] int maxRating = ReportDefaults.MaxRating) =>
        await handler.HandleAsync(new CompareVersionsQuery(id, from, to, maxRating), cancellationToken) is { } comparison
            ? TypedResults.Ok(comparison)
            : NotFound($"App {id} needs classified reviews with at most {maxRating} stars for both versions '{from}' and '{to}'.");

    private static async Task<Results<Ok<ReviewPage>, ProblemHttpResult>> ListReviewsAsync(
        int id, Category? category, string? version, [Range(1, 5)] int? maxRating,
        ListReviewsHandler handler, CancellationToken cancellationToken,
        [Range(1, 1_000_000)] int page = 1, [Range(1, 100)] int pageSize = 20) =>
        await handler.HandleAsync(new ListReviewsQuery(id, category, version, maxRating, page, pageSize), cancellationToken) is { } reviews
            ? TypedResults.Ok(reviews)
            : AppNotFound(id);

    private static ProblemHttpResult AppNotFound(int id) => NotFound($"App {id} does not exist.");

    private static ProblemHttpResult NotFound(string detail) =>
        TypedResults.Problem(detail, statusCode: StatusCodes.Status404NotFound);
}
