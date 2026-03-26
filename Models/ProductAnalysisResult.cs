namespace SentimentApi.Models;

public class ProductAnalysisResult
{
    public string ProductName { get; set; } = "";
    public int TotalReviews { get; set; }
    public int PositiveCount { get; set; }
    public int NegativeCount { get; set; }
    public float SentimentScore { get; set; }
    public float AveragePositiveProbability { get; set; }
    public List<ReviewAnalysisItem> Reviews { get; set; } = new();
}