using Microsoft.EntityFrameworkCore;
using ReviewAnalysis.Application.Abstractions;

namespace ReviewAnalysis.Application.Reports;

public sealed record AppListItem(int Id, string Name, string StoreCategory, int ReviewCount);

public sealed class ListAppsHandler(IAppDbContext context)
{
    public async Task<IReadOnlyList<AppListItem>> HandleAsync(CancellationToken cancellationToken) =>
        await context.Apps.AsNoTracking()
            .OrderBy(app => app.Name)
            .ThenBy(app => app.Id)
            .Select(app => new AppListItem(
                app.Id, app.Name, app.StoreCategory, context.Reviews.Count(review => review.AppId == app.Id)))
            .ToListAsync(cancellationToken);
}
