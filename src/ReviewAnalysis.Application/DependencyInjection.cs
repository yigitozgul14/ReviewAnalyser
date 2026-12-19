using Microsoft.Extensions.DependencyInjection;
using ReviewAnalysis.Application.Classification;
using ReviewAnalysis.Application.Imports;
using ReviewAnalysis.Application.Reports;

namespace ReviewAnalysis.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ImportReviewsHandler>();
        services.AddScoped<ImportAppStoreReviewsHandler>();
        services.AddScoped<ClassifyPendingReviewsHandler>();
        services.AddScoped<RequeueReviewsHandler>();

        services.AddScoped<ListAppsHandler>();
        services.AddScoped<GetAppReportHandler>();
        services.AddScoped<CompareVersionsHandler>();
        services.AddScoped<ListReviewsHandler>();
        services.AddScoped<GetStatusHandler>();

        return services;
    }
}
