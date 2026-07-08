namespace ReviewInsight.Application.Models.Domain;

public class ProductAspectInsight
{
    public string Aspect { get; set; } = "";
    public int PositiveMentions { get; set; }
    public int NegativeMentions { get; set; }
    public int TotalMentions { get; set; }
    public double PositiveShare { get; set; }
    public double NegativeShare { get; set; }
    public string DominantSentiment { get; set; } = "";
    public List<string> PositiveExamples { get; set; } = new();
    public List<string> NegativeExamples { get; set; } = new();
}
