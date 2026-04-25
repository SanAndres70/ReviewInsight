namespace ReviewInsight.Infrastructure.Options;

public class SummaryGenerationOptions
{
    public const string SectionName = "SummaryGeneration";

    public string Provider { get; set; } = "RuleBased";
    public string Endpoint { get; set; } = "http://localhost:11434/api/generate";
    public string Model { get; set; } = "deepseek-r1:1.5b";
    public int TimeoutSeconds { get; set; } = 60;
    public int MaxAspectInsights { get; set; } = 8;
    public int MaxReviewSnippets { get; set; } = 6;
}
