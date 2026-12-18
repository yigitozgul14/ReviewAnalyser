using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Infrastructure.Persistence.Configurations;

internal sealed class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        builder.HasIndex(review => review.StoreReviewId).IsUnique();

        // The worker looks up pending reviews by status.
        builder.HasIndex(review => review.Status);
        builder.Property(review => review.Status).HasConversion<string>();

        builder.HasOne(review => review.App).WithMany().HasForeignKey(review => review.AppId);
        builder.HasMany(review => review.Categories).WithOne().HasForeignKey(category => category.ReviewId);

        // Without its categories loaded, ResetForReclassification would leave the old rows behind.
        builder.Navigation(review => review.Categories).AutoInclude();
    }
}
