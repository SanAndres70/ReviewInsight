namespace ReviewInsight.Application.Models.Domain;

public class ProductAnalysisReport
{
    public string ProductName { get; set; } = "";
    public string? ProductImageUrl { get; set; }
    public string Url { get; set; } = "";
    public int TotalReviews { get; set; }
    public int ProcessedReviewsCount { get; set; }
    public int PositiveCount { get; set; }
    public int NegativeCount { get; set; }
    public int UncertainCount { get; set; }
    public double SentimentScore { get; set; }
    public ProductAspectSummary AspectSummary { get; set; } = new();
    public string Summary { get; set; } = "";
    public string SummarySource { get; set; } = "RuleBased";
    public string CacheStatus { get; set; } = "Miss";
    public int AvailableStoresCount { get; set; }
    public List<StoreAvailability> Stores { get; set; } = new();
    public List<ReviewAnalysis> Reviews { get; set; } = new();
}
