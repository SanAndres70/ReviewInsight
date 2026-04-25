using ReviewInsight.Application.Models.ML;

namespace SentimentApi.Models.DTO;

public class AnalyzedReviewDto
{
    public required string Text { get; set; }
    public SentimentLabel Sentiment { get; set; }
    public float Probability { get; set; }
}
