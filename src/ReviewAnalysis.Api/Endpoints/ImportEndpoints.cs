using ReviewAnalysis.Application.Imports;

namespace ReviewAnalysis.Api.Endpoints;

public static class ImportEndpoints
{
    public static void MapImportEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/api/imports", async (ImportReviewsHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(await handler.HandleAsync(cancellationToken)));
    }
}
