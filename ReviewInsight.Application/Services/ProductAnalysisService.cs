using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Models.ML;
using ReviewInsight.Application.Options;
using ReviewInsight.Application.Services.Interfaces;

namespace ReviewInsight.Application.Services;

public class ProductAnalysisService : IProductAnalysisService
{
    private readonly IReviewSourceService _reviewSourceService;
    private readonly IReviewSentimentService _reviewSentimentService;
    private readonly IAspectExtractionService _aspectExtractionService;
    private readonly ISummaryGenerationService _summaryGenerationService;
    private readonly IProductUrlNormalizer _productUrlNormalizer;
    private readonly IProductAnalysisPersistence _productAnalysisPersistence;
    private readonly IMemoryCache _memoryCache;
    private readonly AnalysisCacheOptions _cacheOptions;

    public ProductAnalysisService(
        IReviewSourceService reviewSourceService,
        IReviewSentimentService reviewSentimentService,
        IAspectExtractionService aspectExtractionService,
        ISummaryGenerationService summaryGenerationService,
        IProductUrlNormalizer productUrlNormalizer,
        IProductAnalysisPersistence productAnalysisPersistence,
        IMemoryCache memoryCache,
        IOptions<AnalysisCacheOptions> cacheOptions)
    {
        _reviewSourceService = reviewSourceService;
        _reviewSentimentService = reviewSentimentService;
        _aspectExtractionService = aspectExtractionService;
        _summaryGenerationService = summaryGenerationService;
        _productUrlNormalizer = productUrlNormalizer;
        _productAnalysisPersistence = productAnalysisPersistence;
        _memoryCache = memoryCache;
        _cacheOptions = cacheOptions.Value;
    }

    public async Task<ProductAnalysisReport> AnalyzeByUrlAsync(ProductAnalysisRequest request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Url))
            throw new ArgumentException("URL товара не указан.");

        var normalizedUrl = _productUrlNormalizer.Normalize(request.Url);
        var cacheKey = BuildCacheKey(normalizedUrl, _cacheOptions.CacheKeyVersion);
        if (!request.ForceRefresh && request.UserId is { } userId && userId != Guid.Empty)
        {
            var historyReport = await _productAnalysisPersistence.GetLatestHistoryReportByNormalizedUrlAsync(
                userId,
                normalizedUrl);

            if (historyReport is not null)
                return CloneReport(historyReport, "History");
        }

        if (_cacheOptions.Enabled
            && !request.ForceRefresh
            && _memoryCache.TryGetValue(cacheKey, out ProductAnalysisReport? cachedReport))
        {
            var memoryHitReport = CloneReport(cachedReport!, "Hit");
            return memoryHitReport;
        }

        if (_cacheOptions.Enabled && !request.ForceRefresh)
        {
            var minUpdatedAtUtc = DateTime.UtcNow.AddMinutes(-Math.Max(1, _cacheOptions.AbsoluteExpirationMinutes));
            var persistedReport = await _productAnalysisPersistence.GetCachedReportAsync(
                normalizedUrl,
                _cacheOptions.CacheKeyVersion,
                minUpdatedAtUtc);

            if (persistedReport is not null)
            {
                _memoryCache.Set(
                    cacheKey,
                    CloneReport(persistedReport, persistedReport.CacheStatus),
                    new MemoryCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow =
                            TimeSpan.FromMinutes(Math.Max(1, _cacheOptions.AbsoluteExpirationMinutes))
                    });

                var persistentHitReport = CloneReport(persistedReport, "Hit");
                return persistentHitReport;
            }
        }

        var productReviewSet = await _reviewSourceService.GetReviewsByUrlAsync(request.Url);

        var analyzedReviews = productReviewSet.Reviews
            .Select(r => _reviewSentimentService.Analyze(r.Text))
            .ToList();

        var processedReviewsCount = analyzedReviews.Count;
        var positiveCount = analyzedReviews.Count(r => r.Sentiment == SentimentLabel.Positive);
        var negativeCount = analyzedReviews.Count(r => r.Sentiment == SentimentLabel.Negative);
        var uncertainCount = analyzedReviews.Count(r => r.Sentiment == SentimentLabel.Uncertain);

        var totalReviews = productReviewSet.TotalReviewEntries > 0
            ? productReviewSet.TotalReviewEntries
            : processedReviewsCount;

        var sentimentScore = processedReviewsCount == 0
            ? 0
            : Math.Round((double)positiveCount / processedReviewsCount * 100, 2);

        var aspects = _aspectExtractionService.Extract(analyzedReviews);

        var fallbackSummary = BuildSummary(
            productReviewSet.ProductName,
            totalReviews,
            processedReviewsCount,
            positiveCount,
            negativeCount,
            uncertainCount,
            aspects);

        var report = new ProductAnalysisReport
        {
            ProductName = productReviewSet.ProductName,
            ProductImageUrl = productReviewSet.ProductImageUrl,
            Url = productReviewSet.Url,
            TotalReviews = totalReviews,
            ProcessedReviewsCount = processedReviewsCount,
            PositiveCount = positiveCount,
            NegativeCount = negativeCount,
            UncertainCount = uncertainCount,
            SentimentScore = sentimentScore,
            AspectSummary = aspects,
            Summary = fallbackSummary,
            CacheStatus = request.ForceRefresh ? "Bypass" : "Miss",
            AvailableStoresCount = productReviewSet.AvailableStoresCount,
            Stores = productReviewSet.Stores,
            Reviews = analyzedReviews
        };

        var generatedSummary = await _summaryGenerationService.GenerateAsync(report, fallbackSummary);
        report.Summary = generatedSummary.Summary;
        report.SummarySource = generatedSummary.Source;

        if (_cacheOptions.Enabled)
        {
            await _productAnalysisPersistence.SaveCachedReportAsync(
                normalizedUrl,
                _cacheOptions.CacheKeyVersion,
                CloneReport(report, report.CacheStatus));

            _memoryCache.Set(
                cacheKey,
                CloneReport(report, report.CacheStatus),
                new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow =
                        TimeSpan.FromMinutes(Math.Max(1, _cacheOptions.AbsoluteExpirationMinutes))
                });
        }

        var result = CloneReport(report, report.CacheStatus);
        await SaveHistoryIfNeededAsync(request.UserId, normalizedUrl, result, report.CacheStatus);

        return result;
    }

    public Task<ProductAnalysisHistoryPage> GetHistoryAsync(
        Guid userId,
        string? productNameQuery,
        string? sortBy,
        bool descending,
        int skip,
        int take)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Некорректный идентификатор пользователя.");

        var normalizedSkip = Math.Max(0, skip);
        var normalizedTake = Math.Clamp(take, 1, 100);
        var normalizedQuery = string.IsNullOrWhiteSpace(productNameQuery)
            ? null
            : productNameQuery.Trim();
        var normalizedSortBy = NormalizeHistorySortBy(sortBy);

        return _productAnalysisPersistence.GetHistoryAsync(
            userId,
            normalizedQuery,
            normalizedSortBy,
            descending,
            normalizedSkip,
            normalizedTake);
    }

    public async Task<ProductAnalysisReport> GetHistoryReportAsync(Guid userId, Guid historyEntryId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Некорректный идентификатор пользователя.");

        if (historyEntryId == Guid.Empty)
            throw new ArgumentException("Некорректный идентификатор истории анализа.");

        var report = await _productAnalysisPersistence.GetHistoryReportAsync(userId, historyEntryId);
        if (report is null)
            throw new KeyNotFoundException("Сохраненный анализ не найден.");

        return CloneReport(report, "History");
    }

    public async Task DeleteHistoryEntryAsync(Guid userId, Guid historyEntryId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Некорректный идентификатор пользователя.");

        if (historyEntryId == Guid.Empty)
            throw new ArgumentException("Некорректный идентификатор истории анализа.");

        var deleted = await _productAnalysisPersistence.DeleteHistoryEntryAsync(userId, historyEntryId);
        if (!deleted)
            throw new KeyNotFoundException("Сохраненный анализ не найден.");
    }

    public Task ClearHistoryAsync(Guid userId, string? productNameQuery)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Некорректный идентификатор пользователя.");

        var normalizedQuery = string.IsNullOrWhiteSpace(productNameQuery)
            ? null
            : productNameQuery.Trim();

        return _productAnalysisPersistence.ClearHistoryAsync(userId, normalizedQuery);
    }

    public async Task<ProductAnalysisReport> ReanalyzeFromHistoryAsync(Guid userId, Guid historyEntryId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Некорректный идентификатор пользователя.");

        if (historyEntryId == Guid.Empty)
            throw new ArgumentException("Некорректный идентификатор истории анализа.");

        var report = await _productAnalysisPersistence.GetHistoryReportAsync(userId, historyEntryId);
        if (report is null)
            throw new KeyNotFoundException("Сохраненный анализ не найден.");

        return await AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = report.Url,
            ForceRefresh = true,
            UserId = userId
        });
    }

    private static string BuildCacheKey(string normalizedUrl, string cacheKeyVersion)
    {
        return $"product-analysis::{cacheKeyVersion}::{normalizedUrl.ToLowerInvariant()}";
    }

    private static string NormalizeHistorySortBy(string? sortBy)
    {
        if (string.IsNullOrWhiteSpace(sortBy))
            return "createdAtUtc";

        return sortBy.Trim().ToLowerInvariant() switch
        {
            "sentimentscore" => "sentimentScore",
            "productname" => "productName",
            _ => "createdAtUtc"
        };
    }

    private Task SaveHistoryIfNeededAsync(
        Guid? userId,
        string normalizedUrl,
        ProductAnalysisReport report,
        string cacheStatus)
    {
        if (!userId.HasValue || userId.Value == Guid.Empty)
            return Task.CompletedTask;

        if (string.Equals(cacheStatus, "Hit", StringComparison.OrdinalIgnoreCase)
            || string.Equals(cacheStatus, "History", StringComparison.OrdinalIgnoreCase))
        {
            return Task.CompletedTask;
        }

        return _productAnalysisPersistence.AddHistoryEntryAsync(userId.Value, normalizedUrl, CloneReport(report, "History"));
    }

    private static string BuildSummary(
        string productName,
        int totalReviews,
        int processedReviewsCount,
        int positiveCount,
        int negativeCount,
        int uncertainCount,
        ProductAspectSummary aspects)
    {
        var usedAspects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var tone = negativeCount == 0 && positiveCount > 0
            ? "воспринимается положительно"
            : positiveCount > negativeCount
            ? "в целом воспринимается положительно"
            : positiveCount < negativeCount
                ? "в целом воспринимается скорее отрицательно"
                : "получает смешанные оценки";

        var prosHighlights = TakeUnused(aspects.Pros, usedAspects);
        var prosText = prosHighlights.Count > 0
            ? $"К основным плюсам относят: {string.Join(", ", prosHighlights)}."
            : "Явно выраженные плюсы пока не выделены.";

        var negativeInsights = aspects.Insights
            .Where(insight => insight.NegativeMentions > 0)
            .OrderByDescending(insight => insight.NegativeMentions)
            .ThenByDescending(insight => insight.NegativeShare)
            .ToList();

        var consHighlights = TakeUnused(aspects.Cons, usedAspects);
        var concernInsights = consHighlights.Count == 0
            ? TakeUnusedInsights(negativeInsights, usedAspects, 3)
            : [];

        var consText = consHighlights.Count > 0
            ? $"К основным минусам относят: {string.Join(", ", consHighlights)}."
            : concernInsights.Count > 0
                ? $"Среди замечаний чаще всего упоминают: {string.Join("; ", concernInsights.Select(FormatNegativeInsight))}."
                : "Явно выраженные минусы пока не выделены.";

        var controversialHighlights = TakeUnused(aspects.Controversial, usedAspects);
        var controversialText = controversialHighlights.Count > 0
            ? $"Спорные характеристики: {string.Join(", ", controversialHighlights)}."
            : string.Empty;

        var aspectBalanceText = BuildAspectBalanceText(aspects, usedAspects);

        var summaryParts = new List<string>
        {
            $"{productName} {tone}.",
            totalReviews > processedReviewsCount
                ? $"На странице найдено {totalReviews} отзывов, из них текстовых для анализа: {processedReviewsCount}. Положительных: {positiveCount}, отрицательных: {negativeCount}, неопределённых: {uncertainCount}."
                : $"Положительных отзывов: {positiveCount}, отрицательных: {negativeCount}, неопределённых: {uncertainCount}.",
            prosText,
            consText
        };

        if (!string.IsNullOrWhiteSpace(controversialText))
            summaryParts.Add(controversialText);

        if (!string.IsNullOrWhiteSpace(aspectBalanceText))
            summaryParts.Add(aspectBalanceText);

        return string.Join(" ", summaryParts);
    }

    private static string BuildAspectBalanceText(ProductAspectSummary aspects, HashSet<string> usedAspects)
    {
        var topInsights = aspects.Insights
            .Where(insight => !usedAspects.Contains(insight.Aspect))
            .Take(2)
            .Select(insight =>
            {
                var aspectLabel = char.ToUpper(insight.Aspect[0]) + insight.Aspect[1..];
                usedAspects.Add(insight.Aspect);

                return insight.DominantSentiment switch
                {
                    "Positive" =>
                        $"{aspectLabel}: {insight.PositiveShare}% положительных упоминаний против {insight.NegativeShare}% отрицательных",
                    "Negative" =>
                        $"{aspectLabel}: {insight.NegativeShare}% отрицательных упоминаний против {insight.PositiveShare}% положительных",
                    _ =>
                        $"{aspectLabel}: мнения разделились почти поровну ({insight.PositiveShare}% / {insight.NegativeShare}%)"
                };
            });

        var topInsightList = topInsights.ToList();
        if (topInsightList.Count == 0)
            return string.Empty;

        return $"Баланс по ключевым характеристикам: {string.Join("; ", topInsightList)}.";
    }

    private static List<string> TakeUnused(IEnumerable<string> aspects, HashSet<string> usedAspects)
    {
        var result = aspects
            .Where(aspect => usedAspects.Add(aspect))
            .ToList();

        return result;
    }

    private static List<ProductAspectInsight> TakeUnusedInsights(
        IEnumerable<ProductAspectInsight> insights,
        HashSet<string> usedAspects,
        int take)
    {
        var result = new List<ProductAspectInsight>();

        foreach (var insight in insights)
        {
            if (!usedAspects.Add(insight.Aspect))
                continue;

            result.Add(insight);

            if (result.Count >= take)
                break;
        }

        return result;
    }

    private static string FormatNegativeInsight(ProductAspectInsight insight)
    {
        var example = insight.NegativeExamples.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(example))
            return insight.Aspect;

        return $"{insight.Aspect} ({TrimExample(example)})";
    }

    private static string TrimExample(string example)
    {
        var trimmed = example.Trim();

        if (trimmed.StartsWith("... ", StringComparison.Ordinal))
            trimmed = trimmed[4..];

        if (trimmed.EndsWith(" ...", StringComparison.Ordinal))
            trimmed = trimmed[..^4];

        trimmed = trimmed.Trim(' ', '.', ',', ';', ':', '(', ')');

        const int maxLength = 90;
        if (trimmed.Length <= maxLength)
            return trimmed;

        var shortened = trimmed[..maxLength];
        var lastWhitespace = shortened.LastIndexOf(' ');

        if (lastWhitespace > 0)
            shortened = shortened[..lastWhitespace];

        return shortened.Trim() + " ...";
    }

    private static ProductAnalysisReport CloneReport(ProductAnalysisReport source, string cacheStatus)
    {
        return new ProductAnalysisReport
        {
            ProductName = source.ProductName,
            ProductImageUrl = source.ProductImageUrl,
            Url = source.Url,
            TotalReviews = source.TotalReviews,
            ProcessedReviewsCount = source.ProcessedReviewsCount,
            PositiveCount = source.PositiveCount,
            NegativeCount = source.NegativeCount,
            UncertainCount = source.UncertainCount,
            SentimentScore = source.SentimentScore,
            Summary = source.Summary,
            SummarySource = source.SummarySource,
            CacheStatus = cacheStatus,
            AvailableStoresCount = source.AvailableStoresCount,
            Stores = source.Stores
                .Select(store => new StoreAvailability
                {
                    StoreId = store.StoreId,
                    Name = store.Name,
                    Address = store.Address,
                    Metro = store.Metro,
                    OpeningHours = store.OpeningHours,
                    StoreUrl = store.StoreUrl,
                    MapQuery = store.MapQuery,
                    AvailabilityType = store.AvailabilityType,
                    EarliestPickupDate = store.EarliestPickupDate,
                    IsOpen24Hours = store.IsOpen24Hours,
                    Latitude = store.Latitude,
                    Longitude = store.Longitude
                })
                .ToList(),
            Reviews = source.Reviews
                .Select(review => new ReviewAnalysis
                {
                    Text = review.Text,
                    Sentiment = review.Sentiment,
                    Probability = review.Probability
                })
                .ToList(),
            AspectSummary = new ProductAspectSummary
            {
                Pros = [.. source.AspectSummary.Pros],
                Cons = [.. source.AspectSummary.Cons],
                Controversial = [.. source.AspectSummary.Controversial],
                Insights = source.AspectSummary.Insights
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
}
