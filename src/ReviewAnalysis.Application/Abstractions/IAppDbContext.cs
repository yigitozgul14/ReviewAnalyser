using Microsoft.EntityFrameworkCore;
using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Application.Abstractions;

public interface IAppDbContext
{
    DbSet<App> Apps { get; }

    DbSet<Review> Reviews { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
