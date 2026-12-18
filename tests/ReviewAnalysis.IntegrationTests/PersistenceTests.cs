using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ReviewAnalysis.Domain;
using ReviewAnalysis.Infrastructure.Persistence;

namespace ReviewAnalysis.IntegrationTests;

// Every step uses its own DbContext, so values are read from PostgreSQL and not from EF Core's memory.
[Collection(ApiCollection.Name)]
public class PersistenceTests(ApiFactory factory)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Migrations_match_the_current_model()
    {
        await InDatabase(context =>
        {
            Assert.False(context.Database.HasPendingModelChanges());
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task Classified_review_is_read_back_with_its_categories()
    {
        var review = CreateReview();
        review.Classify([Category.Bug, Category.Login], "0123456789ab", Now);
        await Save(review);

        await InDatabase(async context =>
        {
            var saved = await context.Reviews.Include(r => r.App).SingleAsync(r => r.Id == review.Id);

            Assert.Equal(ReviewStatus.Classified, saved.Status);
            Assert.Equal([Category.Bug, Category.Login], saved.Categories.Select(c => c.Category).Order());
            Assert.Equal(Now, saved.ClassifiedAt);
            Assert.Equal(review.ReviewedAt, saved.ReviewedAt);
            Assert.Equal(review.App.StoreAppId, saved.App.StoreAppId);
        });
    }

    [Fact]
    public async Task Reclassification_replaces_the_stored_categories()
    {
        var review = CreateReview();
        review.Classify([Category.Bug, Category.Login], "0123456789ab", Now);
        await Save(review);

        await InDatabase(async context =>
        {
            var saved = await context.Reviews.SingleAsync(r => r.Id == review.Id);
            saved.ResetForReclassification();
            await context.SaveChangesAsync();
        });
        await InDatabase(async context =>
        {
            var saved = await context.Reviews.SingleAsync(r => r.Id == review.Id);
            Assert.Empty(saved.Categories);
            saved.Classify([Category.Bug, Category.Ads], "ba9876543210", Now);
            await context.SaveChangesAsync();
        });

        await InDatabase(async context =>
        {
            var saved = await context.Reviews.SingleAsync(r => r.Id == review.Id);
            Assert.Equal([Category.Bug, Category.Ads], saved.Categories.Select(c => c.Category).Order());
        });
    }

    [Fact]
    public async Task Same_store_review_cannot_be_stored_twice()
    {
        var review = CreateReview();
        await Save(review);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => Save(CreateReview(review.StoreReviewId)));

        var postgresException = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgresException.SqlState);
        Assert.Equal("IX_Reviews_StoreReviewId", postgresException.ConstraintName);
    }

    private Task Save(Review review) => InDatabase(async context =>
    {
        context.Reviews.Add(review);
        await context.SaveChangesAsync();
    });

    private async Task InDatabase(Func<AppDbContext, Task> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    // The database is shared between tests, so every review and app gets its own store id.
    private static Review CreateReview(string? storeReviewId = null) =>
        new(
            new App(Guid.NewGuid().ToString(), "Sample App", "Productivity"),
            storeReviewId ?? Guid.NewGuid().ToString(),
            rating: 1,
            version: "1.2.0",
            title: "Crash",
            content: "It crashes on login.",
            reviewedAt: new DateTimeOffset(2026, 12, 5, 20, 0, 0, TimeSpan.FromHours(-7)),
            country: "us");
}
