using SentimentApi.Models.ML;

namespace SentimentApi.Models.Domain;

public class ReviewAnalysis
{
    public string Text { get; set; } = "";
    public SentimentLabel Sentiment { get; set; }
    public float Probability { get; set; }
}