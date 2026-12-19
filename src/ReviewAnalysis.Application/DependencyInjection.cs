using Microsoft.Extensions.DependencyInjection;
using ReviewAnalysis.Application.Classification;
using ReviewAnalysis.Application.Imports;

namespace ReviewAnalysis.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ImportReviewsHandler>();
        services.AddScoped<ClassifyPendingReviewsHandler>();
        services.AddScoped<RequeueReviewsHandler>();

        return services;
    }
}
