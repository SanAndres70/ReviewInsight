using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReviewInsight.Infrastructure.Persistence.Entities;

namespace ReviewInsight.Infrastructure.Persistence.Configurations;

public sealed class ProcessedReviewEntityConfiguration : IEntityTypeConfiguration<ProcessedReviewEntity>
{
    public void Configure(EntityTypeBuilder<ProcessedReviewEntity> builder)
    {
        builder.ToTable("processed_reviews");

        builder.HasKey(entity => entity.Id);

        builder.Property(entity => entity.Text)
            .HasColumnType("text")
            .IsRequired();

        builder.Property(entity => entity.Sentiment)
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(entity => entity.CreatedAtUtc)
            .IsRequired();

        builder.HasIndex(entity => new { entity.AnalysisId, entity.SortOrder })
            .IsUnique();
    }
}
