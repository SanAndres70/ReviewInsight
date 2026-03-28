namespace SentimentApi.Models;

public class AnalyzedReview
{
    public string Text { get; set; } = "";
    public SentimentLabel Sentiment { get; set; }
    public float Probability { get; set; }
}