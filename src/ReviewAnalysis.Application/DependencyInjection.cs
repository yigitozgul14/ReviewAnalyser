using Microsoft.Extensions.DependencyInjection;
using ReviewAnalysis.Application.Imports;

namespace ReviewAnalysis.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ImportReviewsHandler>();

        return services;
    }
}
