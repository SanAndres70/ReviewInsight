namespace SentimentApi.Models.DTO;

public sealed class ProductAnalysisHistoryItemDto
{
    public required Guid Id { get; set; }
    public required string NormalizedUrl { get; set; }
    public required string ProductName { get; set; }
    public required string ProductUrl { get; set; }
    public required string Summary { get; set; }
    public required string SummarySource { get; set; }
    public double SentimentScore { get; set; }
    public int TotalReviews { get; set; }
    public int ProcessedReviewsCount { get; set; }
    public int PositiveCount { get; set; }
    public int NegativeCount { get; set; }
    public int UncertainCount { get; set; }
    public int AvailableStoresCount { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
