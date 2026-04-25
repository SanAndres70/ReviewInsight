using Microsoft.EntityFrameworkCore;
using ReviewInsight.Infrastructure.Persistence.Entities;

namespace ReviewInsight.Infrastructure.Persistence;

public sealed class ReviewInsightDbContext : DbContext
{
    public ReviewInsightDbContext(DbContextOptions<ReviewInsightDbContext> options)
        : base(options)
    {
    }

    public DbSet<UserEntity> Users => Set<UserEntity>();
    public DbSet<CachedProductAnalysisEntity> CachedProductAnalyses => Set<CachedProductAnalysisEntity>();
    public DbSet<ProductAnalysisHistoryEntity> ProductAnalysisHistory => Set<ProductAnalysisHistoryEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ReviewInsightDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
