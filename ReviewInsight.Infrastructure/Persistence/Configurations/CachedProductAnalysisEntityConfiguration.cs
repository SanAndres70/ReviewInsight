using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReviewInsight.Infrastructure.Persistence.Entities;

namespace ReviewInsight.Infrastructure.Persistence.Configurations;

public sealed class CachedProductAnalysisEntityConfiguration : IEntityTypeConfiguration<CachedProductAnalysisEntity>
{
    public void Configure(EntityTypeBuilder<CachedProductAnalysisEntity> builder)
    {
        builder.ToTable("cached_product_analyses");

        builder.HasKey(entity => entity.Id);

        builder.Property(entity => entity.NormalizedUrl)
            .HasMaxLength(1024)
            .IsRequired();

        builder.Property(entity => entity.CacheKeyVersion)
            .HasMaxLength(32)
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

        builder.Property(entity => entity.UpdatedAtUtc)
            .IsRequired();

        builder.Property(entity => entity.ExpiresAtUtc)
            .IsRequired();

        builder.HasIndex(entity => new { entity.NormalizedUrl, entity.CacheKeyVersion })
            .IsUnique();
        builder.HasIndex(entity => entity.ProductUrl);
        builder.HasIndex(entity => entity.ExpiresAtUtc);
    }
}
