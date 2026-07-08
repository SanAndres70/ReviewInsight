namespace ReviewInsight.Infrastructure.Persistence.Entities;

public sealed class CachedProductAnalysisEntity
{
    public Guid Id { get; set; }
    public string NormalizedUrl { get; set; } = string.Empty;
    public string CacheKeyVersion { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string ProductUrl { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string ReportJson { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
}
