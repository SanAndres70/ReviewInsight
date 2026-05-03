namespace ReviewInsight.Infrastructure.Persistence.Entities;

public sealed class ProcessedReviewEntity
{
    public Guid Id { get; set; }
    public Guid AnalysisId { get; set; }
    public int SortOrder { get; set; }
    public string Text { get; set; } = string.Empty;
    public string Sentiment { get; set; } = string.Empty;
    public double SentimentScore { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public ProductAnalysisHistoryEntity? Analysis { get; set; }
}
