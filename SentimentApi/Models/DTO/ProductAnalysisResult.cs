namespace SentimentApi.Models.DTO;

public class ProductAnalysisResult
{
    public required string ProductName { get; set; }
    public string? ProductImageUrl { get; set; }
    public required string Url { get; set; }
    public int TotalReviews { get; set; }
    public int ProcessedReviewsCount { get; set; }
    public int PositiveCount { get; set; }
    public int NegativeCount { get; set; }
    public int UncertainCount { get; set; }
    public double SentimentScore { get; set; }
    public required List<string> Pros { get; set; }
    public required List<string> Cons { get; set; }
    public required List<string> Controversial { get; set; }
    public required List<ProductAspectInsightDto> AspectInsights { get; set; }
    public required string Summary { get; set; }
    public required string SummarySource { get; set; }
    public required string CacheStatus { get; set; }
    public int AvailableStoresCount { get; set; }
    public required List<StoreAvailabilityDto> Stores { get; set; }
    public required List<AnalyzedReviewDto> Reviews { get; set; }
}
