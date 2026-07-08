using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReviewInsight.Infrastructure.Persistence.Entities;

namespace ReviewInsight.Infrastructure.Persistence.Configurations;

public sealed class AnalysisAspectEntityConfiguration : IEntityTypeConfiguration<AnalysisAspectEntity>
{
    public void Configure(EntityTypeBuilder<AnalysisAspectEntity> builder)
    {
        builder.ToTable("analysis_aspects");

        builder.HasKey(entity => entity.Id);

        builder.Property(entity => entity.AspectText)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(entity => entity.AspectType)
            .HasMaxLength(32)
            .IsRequired();

        builder.HasIndex(entity => new { entity.AnalysisId, entity.AspectText, entity.AspectType })
            .IsUnique();
    }
}
