namespace ReviewInsight.Application.Models.Domain;

public sealed class SummaryGenerationResult
{
    public string Summary { get; set; } = "";
    public string Source { get; set; } = "RuleBased";
}
