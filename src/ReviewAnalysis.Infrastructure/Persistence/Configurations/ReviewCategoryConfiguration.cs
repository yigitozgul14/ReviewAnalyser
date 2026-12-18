using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReviewAnalysis.Domain;

namespace ReviewAnalysis.Infrastructure.Persistence.Configurations;

internal sealed class ReviewCategoryConfiguration : IEntityTypeConfiguration<ReviewCategory>
{
    public void Configure(EntityTypeBuilder<ReviewCategory> builder)
    {
        builder.ToTable("ReviewCategories");
        builder.HasKey(reviewCategory => new { reviewCategory.ReviewId, reviewCategory.Category });
        builder.Property(reviewCategory => reviewCategory.Category).HasConversion<string>();
    }
}
