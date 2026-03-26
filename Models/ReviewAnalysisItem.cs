namespace SentimentApi.Models;

public class ReviewAnalysisItem
{
    public string Text { get; set; } = "";
    public bool IsPositive { get; set; }
    public float Probability { get; set; }
}