using ReviewInsight.Application.Models.Domain;

namespace ReviewInsight.Application.Services.Interfaces;

public interface IProductAnalysisPersistence
{
    Task<ProductAnalysisReport?> GetCachedReportAsync(
        string normalizedUrl,
        string cacheKeyVersion,
        DateTime minUpdatedAtUtc);
    Task SaveCachedReportAsync(string normalizedUrl, string cacheKeyVersion, ProductAnalysisReport report);
    Task AddHistoryEntryAsync(Guid userId, string normalizedUrl, ProductAnalysisReport report);
    Task<ProductAnalysisReport?> GetLatestHistoryReportByNormalizedUrlAsync(Guid userId, string normalizedUrl);
    Task<ProductAnalysisHistoryPage> GetHistoryAsync(
        Guid userId,
        string? productNameQuery,
        string sortBy,
        bool descending,
        int skip,
        int take);
    Task<ProductAnalysisReport?> GetHistoryReportAsync(Guid userId, Guid historyEntryId);
    Task<bool> DeleteHistoryEntryAsync(Guid userId, Guid historyEntryId);
    Task<int> ClearHistoryAsync(Guid userId, string? productNameQuery);
}
