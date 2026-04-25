using ReviewInsight.Application.Models.Domain;

namespace ReviewInsight.Application.Services.Interfaces;

public interface ISummaryGenerationService
{
    Task<SummaryGenerationResult> GenerateAsync(ProductAnalysisReport report, string fallbackSummary);
}
