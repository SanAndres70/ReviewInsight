using SentimentApi.Models.Domain;
using SentimentApi.Services.Interfaces;

namespace SentimentApi.Services;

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
