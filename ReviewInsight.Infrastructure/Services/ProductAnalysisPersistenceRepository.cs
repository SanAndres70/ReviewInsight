using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Options;
using ReviewInsight.Application.Services.Interfaces;
using ReviewInsight.Infrastructure.Persistence;
using ReviewInsight.Infrastructure.Persistence.Entities;
using ReviewInsight.Infrastructure.Persistence.Mappers;

namespace ReviewInsight.Infrastructure.Services;

public sealed class ProductAnalysisPersistenceRepository : IProductAnalysisPersistence
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly ReviewInsightDbContext _dbContext;
    private readonly AnalysisCacheOptions _cacheOptions;

    public ProductAnalysisPersistenceRepository(
        ReviewInsightDbContext dbContext,
        IOptions<AnalysisCacheOptions> cacheOptions)
    {
        _dbContext = dbContext;
        _cacheOptions = cacheOptions.Value;
    }

    public async Task<ProductAnalysisReport?> GetCachedReportAsync(
        string normalizedUrl,
        string cacheKeyVersion,
        DateTime minUpdatedAtUtc)
    {
        var entity = await _dbContext.CachedProductAnalyses
            .AsNoTracking()
            .FirstOrDefaultAsync(item =>
                item.NormalizedUrl == normalizedUrl
                && item.CacheKeyVersion == cacheKeyVersion
                && item.UpdatedAtUtc >= minUpdatedAtUtc);

        if (entity is null)
            return null;

        return JsonSerializer.Deserialize<ProductAnalysisReport>(entity.ReportJson, JsonOptions);
    }

    public async Task SaveCachedReportAsync(string normalizedUrl, string cacheKeyVersion, ProductAnalysisReport report)
    {
        var entity = await _dbContext.CachedProductAnalyses
            .FirstOrDefaultAsync(item =>
                item.NormalizedUrl == normalizedUrl && item.CacheKeyVersion == cacheKeyVersion);

        if (entity is null)
        {
            entity = new CachedProductAnalysisEntity
            {
                Id = Guid.NewGuid(),
                NormalizedUrl = normalizedUrl,
                CacheKeyVersion = cacheKeyVersion
            };

            _dbContext.CachedProductAnalyses.Add(entity);
        }

        var updatedAtUtc = DateTime.UtcNow;
        entity.ProductName = report.ProductName;
        entity.ProductUrl = report.Url;
        entity.Source = ResolveSource(report.Url);
        entity.ReportJson = JsonSerializer.Serialize(report, JsonOptions);
        entity.UpdatedAtUtc = updatedAtUtc;
        entity.ExpiresAtUtc = updatedAtUtc.AddMinutes(Math.Max(1, _cacheOptions.AbsoluteExpirationMinutes));

        await _dbContext.SaveChangesAsync();
    }

    public async Task AddHistoryEntryAsync(Guid userId, string normalizedUrl, ProductAnalysisReport report)
    {
        var historyReport = CloneReport(report, "History");
        var reportJson = JsonSerializer.Serialize(historyReport, JsonOptions);
        var latestReportJson = await _dbContext.ProductAnalysisHistory
            .AsNoTracking()
            .Where(item => item.UserId == userId && item.NormalizedUrl == normalizedUrl)
            .OrderByDescending(item => item.CreatedAtUtc)
            .ThenByDescending(item => item.Id)
            .Select(item => item.ReportJson)
            .FirstOrDefaultAsync();

        if (string.Equals(latestReportJson, reportJson, StringComparison.Ordinal))
            return;

        var createdAtUtc = DateTime.UtcNow;
        var historyEntity = new ProductAnalysisHistoryEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            NormalizedUrl = normalizedUrl,
            ProductName = historyReport.ProductName,
            ProductUrl = historyReport.Url,
            Source = ResolveSource(historyReport.Url),
            ReportJson = reportJson,
            Summary = historyReport.Summary,
            SummarySource = historyReport.SummarySource,
            SentimentScore = historyReport.SentimentScore,
            TotalReviews = historyReport.TotalReviews,
            ProcessedReviewsCount = historyReport.ProcessedReviewsCount,
            PositiveCount = historyReport.PositiveCount,
            NegativeCount = historyReport.NegativeCount,
            UncertainCount = historyReport.UncertainCount,
            AvailableStoresCount = historyReport.AvailableStoresCount,
            CreatedAtUtc = createdAtUtc
        };

        historyEntity.ProcessedReviews.AddRange(ProcessedReviewEntityMapper.ToEntities(
            historyEntity.Id,
            historyReport.Reviews,
            createdAtUtc));
        historyEntity.AnalysisAspects.AddRange(BuildAnalysisAspects(historyEntity.Id, historyReport));

        _dbContext.ProductAnalysisHistory.Add(historyEntity);

        await _dbContext.SaveChangesAsync();
    }

    public async Task<ProductAnalysisReport?> GetLatestHistoryReportByNormalizedUrlAsync(
        Guid userId,
        string normalizedUrl)
    {
        var reportJson = await _dbContext.ProductAnalysisHistory
            .AsNoTracking()
            .Where(item => item.UserId == userId && item.NormalizedUrl == normalizedUrl)
            .OrderByDescending(item => item.CreatedAtUtc)
            .ThenByDescending(item => item.Id)
            .Select(item => item.ReportJson)
            .FirstOrDefaultAsync();

        return reportJson is null
            ? null
            : JsonSerializer.Deserialize<ProductAnalysisReport>(reportJson, JsonOptions);
    }

    public async Task<ProductAnalysisHistoryPage> GetHistoryAsync(
        Guid userId,
        string? productNameQuery,
        string sortBy,
        bool descending,
        int skip,
        int take)
    {
        var query = _dbContext.ProductAnalysisHistory
            .AsNoTracking()
            .Where(item => item.UserId == userId);

        if (!string.IsNullOrWhiteSpace(productNameQuery))
        {
            var normalizedQuery = productNameQuery.Trim();
            query = query.Where(item => EF.Functions.ILike(item.ProductName, $"%{normalizedQuery}%"));
        }

        var totalCount = await query.CountAsync();

        query = ApplyOrdering(query, sortBy, descending);

        var items = await query
            .Skip(skip)
            .Take(take)
            .Select(item => new ProductAnalysisHistoryEntry
            {
                Id = item.Id,
                UserId = item.UserId,
                NormalizedUrl = item.NormalizedUrl,
                ProductName = item.ProductName,
                ProductUrl = item.ProductUrl,
                Summary = item.Summary,
                SummarySource = item.SummarySource,
                SentimentScore = item.SentimentScore,
                TotalReviews = item.TotalReviews,
                ProcessedReviewsCount = item.ProcessedReviewsCount,
                PositiveCount = item.PositiveCount,
                NegativeCount = item.NegativeCount,
                UncertainCount = item.UncertainCount,
                AvailableStoresCount = item.AvailableStoresCount,
                CreatedAtUtc = item.CreatedAtUtc
            })
            .ToListAsync();

        return new ProductAnalysisHistoryPage
        {
            ProductNameQuery = productNameQuery ?? string.Empty,
            SortBy = sortBy,
            Descending = descending,
            Skip = skip,
            Take = take,
            TotalCount = totalCount,
            Items = items
        };
    }

    public async Task<ProductAnalysisReport?> GetHistoryReportAsync(Guid userId, Guid historyEntryId)
    {
        var entity = await _dbContext.ProductAnalysisHistory
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.UserId == userId && item.Id == historyEntryId);

        if (entity is null)
            return null;

        return JsonSerializer.Deserialize<ProductAnalysisReport>(entity.ReportJson, JsonOptions);
    }

    public async Task<bool> DeleteHistoryEntryAsync(Guid userId, Guid historyEntryId)
    {
        var entity = await _dbContext.ProductAnalysisHistory
            .FirstOrDefaultAsync(item => item.UserId == userId && item.Id == historyEntryId);

        if (entity is null)
            return false;

        _dbContext.ProductAnalysisHistory.Remove(entity);
        await _dbContext.SaveChangesAsync();
        return true;
    }

    public async Task<int> ClearHistoryAsync(Guid userId, string? productNameQuery)
    {
        var query = _dbContext.ProductAnalysisHistory
            .Where(item => item.UserId == userId);

        if (!string.IsNullOrWhiteSpace(productNameQuery))
        {
            var normalizedQuery = productNameQuery.Trim();
            query = query.Where(item => EF.Functions.ILike(item.ProductName, $"%{normalizedQuery}%"));
        }

        return await query.ExecuteDeleteAsync();
    }

    private static IQueryable<ProductAnalysisHistoryEntity> ApplyOrdering(
        IQueryable<ProductAnalysisHistoryEntity> query,
        string sortBy,
        bool descending)
    {
        return (sortBy, descending) switch
        {
            ("sentimentScore", true) => query
                .OrderByDescending(item => item.SentimentScore)
                .ThenByDescending(item => item.CreatedAtUtc),
            ("sentimentScore", false) => query
                .OrderBy(item => item.SentimentScore)
                .ThenByDescending(item => item.CreatedAtUtc),
            ("productName", true) => query
                .OrderByDescending(item => item.ProductName)
                .ThenByDescending(item => item.CreatedAtUtc),
            ("productName", false) => query
                .OrderBy(item => item.ProductName)
                .ThenByDescending(item => item.CreatedAtUtc),
            (_, true) => query.OrderByDescending(item => item.CreatedAtUtc),
            _ => query.OrderBy(item => item.CreatedAtUtc)
        };
    }

    private static ProductAnalysisReport CloneReport(ProductAnalysisReport report, string cacheStatus)
    {
        return new ProductAnalysisReport
        {
            ProductName = report.ProductName,
            ProductImageUrl = report.ProductImageUrl,
            Url = report.Url,
            TotalReviews = report.TotalReviews,
            ProcessedReviewsCount = report.ProcessedReviewsCount,
            PositiveCount = report.PositiveCount,
            NegativeCount = report.NegativeCount,
            UncertainCount = report.UncertainCount,
            SentimentScore = report.SentimentScore,
            Summary = report.Summary,
            SummarySource = report.SummarySource,
            CacheStatus = cacheStatus,
            AvailableStoresCount = report.AvailableStoresCount,
            Stores = report.Stores
                .Select(store => new StoreAvailability
                {
                    StoreId = store.StoreId,
                    Name = store.Name,
                    Address = store.Address,
                    Metro = store.Metro,
                    OpeningHours = store.OpeningHours,
                    EarliestPickupDate = store.EarliestPickupDate,
                    AvailabilityType = store.AvailabilityType,
                    StoreUrl = store.StoreUrl,
                    IsOpen24Hours = store.IsOpen24Hours
                })
                .ToList(),
            Reviews = report.Reviews
                .Select(review => new ReviewAnalysis
                {
                    Text = review.Text,
                    Sentiment = review.Sentiment,
                    Probability = review.Probability
                })
                .ToList(),
            AspectSummary = new ProductAspectSummary
            {
                Pros = [.. report.AspectSummary.Pros],
                Cons = [.. report.AspectSummary.Cons],
                Controversial = [.. report.AspectSummary.Controversial],
                Insights = report.AspectSummary.Insights
                    .Select(insight => new ProductAspectInsight
                    {
                        Aspect = insight.Aspect,
                        PositiveMentions = insight.PositiveMentions,
                        NegativeMentions = insight.NegativeMentions,
                        TotalMentions = insight.TotalMentions,
                        PositiveShare = insight.PositiveShare,
                        NegativeShare = insight.NegativeShare,
                        DominantSentiment = insight.DominantSentiment,
                        PositiveExamples = [.. insight.PositiveExamples],
                        NegativeExamples = [.. insight.NegativeExamples]
                    })
                    .ToList()
            }
        };
    }

    private static IReadOnlyCollection<AnalysisAspectEntity> BuildAnalysisAspects(
        Guid analysisId,
        ProductAnalysisReport report)
    {
        var aspects = new Dictionary<string, AnalysisAspectEntity>(StringComparer.OrdinalIgnoreCase);

        foreach (var insight in report.AspectSummary.Insights)
        {
            var type = insight.DominantSentiment switch
            {
                "Positive" => "Pro",
                "Negative" => "Con",
                _ => "Controversial"
            };

            UpsertAspect(
                aspects,
                analysisId,
                insight.Aspect,
                type,
                Math.Max(1, insight.TotalMentions),
                insight.PositiveMentions,
                insight.NegativeMentions);
        }

        foreach (var pro in report.AspectSummary.Pros)
            UpsertAspect(aspects, analysisId, pro, "Pro", 1, 1, 0);

        foreach (var con in report.AspectSummary.Cons)
            UpsertAspect(aspects, analysisId, con, "Con", 1, 0, 1);

        foreach (var controversial in report.AspectSummary.Controversial)
            UpsertAspect(aspects, analysisId, controversial, "Controversial", 1, 1, 1);

        return aspects.Values.ToList();
    }

    private static void UpsertAspect(
        IDictionary<string, AnalysisAspectEntity> aspects,
        Guid analysisId,
        string aspectText,
        string aspectType,
        int mentionCount,
        int positiveMentions,
        int negativeMentions)
    {
        if (string.IsNullOrWhiteSpace(aspectText))
            return;

        var normalizedText = aspectText.Trim();
        var key = $"{normalizedText}|{aspectType}";
        if (aspects.TryGetValue(key, out var existing))
        {
            existing.MentionCount = Math.Max(existing.MentionCount, mentionCount);
            existing.PositiveMentions = Math.Max(existing.PositiveMentions, positiveMentions);
            existing.NegativeMentions = Math.Max(existing.NegativeMentions, negativeMentions);
            return;
        }

        aspects[key] = new AnalysisAspectEntity
        {
            Id = Guid.NewGuid(),
            AnalysisId = analysisId,
            AspectText = normalizedText,
            AspectType = aspectType,
            MentionCount = Math.Max(1, mentionCount),
            PositiveMentions = Math.Max(0, positiveMentions),
            NegativeMentions = Math.Max(0, negativeMentions)
        };
    }

    private static string ResolveSource(string productUrl)
    {
        if (!Uri.TryCreate(productUrl, UriKind.Absolute, out var uri))
            return "Unknown";

        var host = uri.Host.ToLowerInvariant();
        if (host.Contains("mvideo.ru", StringComparison.Ordinal))
            return "M.Video";
        if (host.Contains("eldorado.ru", StringComparison.Ordinal))
            return "Eldorado";
        if (host.Contains("dns-shop.ru", StringComparison.Ordinal))
            return "DNS";

        return host;
    }
}
