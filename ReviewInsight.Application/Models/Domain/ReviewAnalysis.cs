using ReviewInsight.Application.Models.ML;

namespace ReviewInsight.Application.Models.Domain;

public class ReviewAnalysis
{
    public string Text { get; set; } = "";
    public SentimentLabel Sentiment { get; set; }
    public float Probability { get; set; }
}