using ReviewInsight.Application.Models.Domain;

namespace ReviewInsight.Application.Services.Interfaces;

public interface IProductAnalysisService
{
    Task<ProductAnalysisReport> AnalyzeByUrlAsync(ProductAnalysisRequest request);
    Task<ProductAnalysisHistoryPage> GetHistoryAsync(
        Guid userId,
        string? productNameQuery,
        string? sortBy,
        bool descending,
        int skip,
        int take);
    Task<ProductAnalysisReport> GetHistoryReportAsync(Guid userId, Guid historyEntryId);
    Task DeleteHistoryEntryAsync(Guid userId, Guid historyEntryId);
    Task ClearHistoryAsync(Guid userId, string? productNameQuery);
    Task<ProductAnalysisReport> ReanalyzeFromHistoryAsync(Guid userId, Guid historyEntryId);
}
