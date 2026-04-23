using SentimentApi.Models.Domain;

namespace SentimentApi.Services.Interfaces;

public interface ISummaryGenerationService
{
    Task<SummaryGenerationResult> GenerateAsync(ProductAnalysisReport report, string fallbackSummary);
}
