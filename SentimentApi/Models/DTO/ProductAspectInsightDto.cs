namespace SentimentApi.Models.DTO;

public class ProductAspectInsightDto
{
    public required string Aspect { get; set; }
    public int PositiveMentions { get; set; }
    public int NegativeMentions { get; set; }
    public int TotalMentions { get; set; }
    public double PositiveShare { get; set; }
    public double NegativeShare { get; set; }
    public required string DominantSentiment { get; set; }
    public required List<string> PositiveExamples { get; set; }
    public required List<string> NegativeExamples { get; set; }
}
