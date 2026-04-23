namespace SentimentApi.Models.Domain;

public class ProductAnalysisReport
{
    public string ProductName { get; set; } = "";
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
    public List<ReviewAnalysis> Reviews { get; set; } = new();
}
