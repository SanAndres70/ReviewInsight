namespace SentimentApi.Models.DTO;

public class ProductAnalysisResult
{
    public string ProductName { get; set; } = "";
    public string Url { get; set; } = "";
    public int TotalReviews { get; set; }
    public int ProcessedReviewsCount { get; set; }
    public int PositiveCount { get; set; }
    public int NegativeCount { get; set; }
    public int UncertainCount { get; set; }
    public double SentimentScore { get; set; }
    public List<string> Pros { get; set; } = new();
    public List<string> Cons { get; set; } = new();
    public List<string> Controversial { get; set; } = new();
    public List<ProductAspectInsightDto> AspectInsights { get; set; } = new();
    public string Summary { get; set; } = "";
    public string SummarySource { get; set; } = "";
    public List<AnalyzedReviewDto> Reviews { get; set; } = new();
}
