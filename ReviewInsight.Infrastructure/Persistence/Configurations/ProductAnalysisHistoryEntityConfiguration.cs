using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReviewInsight.Infrastructure.Persistence.Entities;

namespace ReviewInsight.Infrastructure.Persistence.Configurations;

public sealed class ProductAnalysisHistoryEntityConfiguration : IEntityTypeConfiguration<ProductAnalysisHistoryEntity>
{
    public void Configure(EntityTypeBuilder<ProductAnalysisHistoryEntity> builder)
    {
        builder.ToTable("product_analysis_history");

        builder.HasKey(entity => entity.Id);

        builder.Property(entity => entity.NormalizedUrl)
            .HasMaxLength(1024)
            .IsRequired();

        builder.Property(entity => entity.ProductName)
            .HasMaxLength(512)
            .IsRequired();

        builder.Property(entity => entity.ProductUrl)
            .HasMaxLength(2048)
            .IsRequired();

        builder.Property(entity => entity.Source)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(entity => entity.ReportJson)
            .HasColumnType("text")
            .IsRequired();

        builder.Property(entity => entity.Summary)
            .HasColumnType("text")
            .IsRequired();

        builder.Property(entity => entity.SummarySource)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(entity => entity.CreatedAtUtc)
            .IsRequired();

        builder.HasOne(entity => entity.User)
            .WithMany(user => user.ProductAnalysisHistory)
            .HasForeignKey(entity => entity.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(entity => entity.ProcessedReviews)
            .WithOne(review => review.Analysis)
            .HasForeignKey(review => review.AnalysisId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(entity => entity.AnalysisAspects)
            .WithOne(aspect => aspect.Analysis)
            .HasForeignKey(aspect => aspect.AnalysisId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(entity => new { entity.UserId, entity.CreatedAtUtc });
        builder.HasIndex(entity => new { entity.UserId, entity.NormalizedUrl, entity.CreatedAtUtc });
        builder.HasIndex(entity => entity.ProductUrl);
    }
}
