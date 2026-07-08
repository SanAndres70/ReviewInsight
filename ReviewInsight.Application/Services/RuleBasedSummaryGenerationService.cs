using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Services.Interfaces;

namespace ReviewInsight.Application.Services;

public sealed class RuleBasedSummaryGenerationService : ISummaryGenerationService
{
    public Task<SummaryGenerationResult> GenerateAsync(ProductAnalysisReport report, string fallbackSummary)
    {
        return Task.FromResult(new SummaryGenerationResult
        {
            Summary = fallbackSummary,
            Source = "RuleBased"
        });
    }
}
