namespace ReviewInsight.Infrastructure.Persistence.Entities;

public sealed class ProductAnalysisHistoryEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string NormalizedUrl { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string ProductUrl { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string ReportJson { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string SummarySource { get; set; } = string.Empty;
    public double SentimentScore { get; set; }
    public int TotalReviews { get; set; }
    public int ProcessedReviewsCount { get; set; }
    public int PositiveCount { get; set; }
    public int NegativeCount { get; set; }
    public int UncertainCount { get; set; }
    public int AvailableStoresCount { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public UserEntity? User { get; set; }
    public List<ProcessedReviewEntity> ProcessedReviews { get; set; } = new();
    public List<AnalysisAspectEntity> AnalysisAspects { get; set; } = new();
}
