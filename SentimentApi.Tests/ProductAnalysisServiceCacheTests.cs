using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Models.ML;
using ReviewInsight.Application.Options;
using ReviewInsight.Application.Services;
using ReviewInsight.Infrastructure.Services;
using ReviewInsight.Application.Services.Interfaces;

namespace SentimentApi.Tests;

public sealed class ProductAnalysisServiceCacheTests
{
    [Fact]
    public async Task AnalyzeByUrlAsync_ReturnsCachedReport_OnRepeatedRequest()
    {
        var reviewSource = new CountingReviewSourceService();
        var sentimentService = new CountingReviewSentimentService();
        var aspectService = new StubAspectExtractionService();
        var summaryService = new CountingSummaryGenerationService();
        var persistence = new InMemoryProductAnalysisPersistence();

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());

        var service = new ProductAnalysisService(
            reviewSource,
            sentimentService,
            aspectService,
            summaryService,
            new ProductUrlNormalizerService(),
            persistence,
            memoryCache,
            Microsoft.Extensions.Options.Options.Create(new AnalysisCacheOptions
            {
                Enabled = true,
                AbsoluteExpirationMinutes = 30,
                CacheKeyVersion = "v1"
            }));

        var request = new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-product-123456",
            ForceRefresh = false
        };

        var first = await service.AnalyzeByUrlAsync(request);
        var second = await service.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-product-123456/"
        });

        Assert.NotSame(first, second);
        Assert.Equal("Hit", second.CacheStatus);
        Assert.Equal(1, reviewSource.CallCount);
        Assert.Equal(1, sentimentService.CallCount);
        Assert.Equal(1, summaryService.CallCount);
    }

    [Fact]
    public async Task AnalyzeByUrlAsync_ReturnsDetachedCachedCopy()
    {
        var reviewSource = new CountingReviewSourceService();
        var sentimentService = new CountingReviewSentimentService();
        var aspectService = new StubAspectExtractionService();
        var summaryService = new CountingSummaryGenerationService();
        var persistence = new InMemoryProductAnalysisPersistence();

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());

        var service = new ProductAnalysisService(
            reviewSource,
            sentimentService,
            aspectService,
            summaryService,
            new ProductUrlNormalizerService(),
            persistence,
            memoryCache,
            Microsoft.Extensions.Options.Options.Create(new AnalysisCacheOptions
            {
                Enabled = true,
                AbsoluteExpirationMinutes = 30,
                CacheKeyVersion = "v1"
            }));

        var first = await service.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-product-123456"
        });

        first.CacheStatus = "Corrupted";
        first.Reviews[0].Text = "Mutated";
        first.AspectSummary.Pros[0] = "сломано";

        var second = await service.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-product-123456"
        });

        Assert.Equal("Hit", second.CacheStatus);
        Assert.Equal("Плюсы Тихий", second.Reviews[0].Text);
        Assert.Equal("тихий", second.AspectSummary.Pros[0]);
    }

    [Fact]
    public async Task AnalyzeByUrlAsync_UsesSameCacheKey_ForMvideoUrlVariants()
    {
        var reviewSource = new CountingReviewSourceService();
        var sentimentService = new CountingReviewSentimentService();
        var aspectService = new StubAspectExtractionService();
        var summaryService = new CountingSummaryGenerationService();
        var persistence = new InMemoryProductAnalysisPersistence();

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());

        var service = new ProductAnalysisService(
            reviewSource,
            sentimentService,
            aspectService,
            summaryService,
            new ProductUrlNormalizerService(),
            persistence,
            memoryCache,
            Microsoft.Extensions.Options.Options.Create(new AnalysisCacheOptions
            {
                Enabled = true,
                AbsoluteExpirationMinutes = 30,
                CacheKeyVersion = "v1"
            }));

        await service.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-product-123456?utm_source=campaign"
        });

        await service.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-product-123456/reviews/#top"
        });

        Assert.Equal(1, reviewSource.CallCount);
        Assert.Equal(1, sentimentService.CallCount);
        Assert.Equal(1, summaryService.CallCount);
    }

    [Fact]
    public async Task AnalyzeByUrlAsync_DoesNotUseCache_WhenDisabled()
    {
        var reviewSource = new CountingReviewSourceService();
        var sentimentService = new CountingReviewSentimentService();
        var aspectService = new StubAspectExtractionService();
        var summaryService = new CountingSummaryGenerationService();
        var persistence = new InMemoryProductAnalysisPersistence();

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());

        var service = new ProductAnalysisService(
            reviewSource,
            sentimentService,
            aspectService,
            summaryService,
            new ProductUrlNormalizerService(),
            persistence,
            memoryCache,
            Microsoft.Extensions.Options.Options.Create(new AnalysisCacheOptions
            {
                Enabled = false,
                AbsoluteExpirationMinutes = 30,
                CacheKeyVersion = "v1"
            }));

        var request = new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-product-123456"
        };

        await service.AnalyzeByUrlAsync(request);
        await service.AnalyzeByUrlAsync(request);

        Assert.Equal(2, reviewSource.CallCount);
        Assert.Equal(2, sentimentService.CallCount);
        Assert.Equal(2, summaryService.CallCount);
    }

    [Fact]
    public async Task AnalyzeByUrlAsync_BypassesCache_WhenForceRefreshIsTrue()
    {
        var reviewSource = new CountingReviewSourceService();
        var sentimentService = new CountingReviewSentimentService();
        var aspectService = new StubAspectExtractionService();
        var summaryService = new CountingSummaryGenerationService();
        var persistence = new InMemoryProductAnalysisPersistence();

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());

        var service = new ProductAnalysisService(
            reviewSource,
            sentimentService,
            aspectService,
            summaryService,
            new ProductUrlNormalizerService(),
            persistence,
            memoryCache,
            Microsoft.Extensions.Options.Options.Create(new AnalysisCacheOptions
            {
                Enabled = true,
                AbsoluteExpirationMinutes = 30,
                CacheKeyVersion = "v1"
            }));

        await service.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-product-123456"
        });

        var refreshed = await service.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-product-123456",
            ForceRefresh = true
        });

        Assert.Equal("Bypass", refreshed.CacheStatus);
        Assert.Equal(2, reviewSource.CallCount);
        Assert.Equal(2, sentimentService.CallCount);
        Assert.Equal(2, summaryService.CallCount);
    }

    [Fact]
    public async Task AnalyzeByUrlAsync_SeparatesCacheEntries_ByCacheKeyVersion()
    {
        var reviewSource = new CountingReviewSourceService();
        var sentimentService = new CountingReviewSentimentService();
        var aspectService = new StubAspectExtractionService();
        var summaryService = new CountingSummaryGenerationService();
        var persistence = new InMemoryProductAnalysisPersistence();

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());

        var serviceV1 = new ProductAnalysisService(
            reviewSource,
            sentimentService,
            aspectService,
            summaryService,
            new ProductUrlNormalizerService(),
            persistence,
            memoryCache,
            Microsoft.Extensions.Options.Options.Create(new AnalysisCacheOptions
            {
                Enabled = true,
                AbsoluteExpirationMinutes = 30,
                CacheKeyVersion = "v1"
            }));

        var serviceV2 = new ProductAnalysisService(
            reviewSource,
            sentimentService,
            aspectService,
            summaryService,
            new ProductUrlNormalizerService(),
            persistence,
            memoryCache,
            Microsoft.Extensions.Options.Options.Create(new AnalysisCacheOptions
            {
                Enabled = true,
                AbsoluteExpirationMinutes = 30,
                CacheKeyVersion = "v2"
            }));

        await serviceV1.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-product-123456"
        });

        await serviceV2.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-product-123456"
        });

        Assert.Equal(2, reviewSource.CallCount);
        Assert.Equal(2, sentimentService.CallCount);
        Assert.Equal(2, summaryService.CallCount);
    }

    [Fact]
    public async Task AnalyzeByUrlAsync_UsesPersistentCacheAcrossServiceInstances()
    {
        var reviewSource = new CountingReviewSourceService();
        var sentimentService = new CountingReviewSentimentService();
        var aspectService = new StubAspectExtractionService();
        var summaryService = new CountingSummaryGenerationService();
        var persistence = new InMemoryProductAnalysisPersistence();

        using var firstMemoryCache = new MemoryCache(new MemoryCacheOptions());
        using var secondMemoryCache = new MemoryCache(new MemoryCacheOptions());

        var serviceV1 = new ProductAnalysisService(
            reviewSource,
            sentimentService,
            aspectService,
            summaryService,
            new ProductUrlNormalizerService(),
            persistence,
            firstMemoryCache,
            Microsoft.Extensions.Options.Options.Create(new AnalysisCacheOptions
            {
                Enabled = true,
                AbsoluteExpirationMinutes = 30,
                CacheKeyVersion = "v1"
            }));

        var serviceV2 = new ProductAnalysisService(
            reviewSource,
            sentimentService,
            aspectService,
            summaryService,
            new ProductUrlNormalizerService(),
            persistence,
            secondMemoryCache,
            Microsoft.Extensions.Options.Options.Create(new AnalysisCacheOptions
            {
                Enabled = true,
                AbsoluteExpirationMinutes = 30,
                CacheKeyVersion = "v1"
            }));

        await serviceV1.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-product-123456"
        });

        var second = await serviceV2.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-product-123456"
        });

        Assert.Equal("Hit", second.CacheStatus);
        Assert.Equal(1, reviewSource.CallCount);
        Assert.Equal(1, sentimentService.CallCount);
        Assert.Equal(1, summaryService.CallCount);
    }

    [Fact]
    public async Task AnalyzeByUrlAsync_IgnoresExpiredPersistentCache()
    {
        var reviewSource = new CountingReviewSourceService();
        var sentimentService = new CountingReviewSentimentService();
        var aspectService = new StubAspectExtractionService();
        var summaryService = new CountingSummaryGenerationService();
        var persistence = new InMemoryProductAnalysisPersistence();
        var normalizedUrl = "https://www.mvideo.ru/products/test-product-123456";

        using var firstMemoryCache = new MemoryCache(new MemoryCacheOptions());
        using var secondMemoryCache = new MemoryCache(new MemoryCacheOptions());

        var serviceV1 = new ProductAnalysisService(
            reviewSource,
            sentimentService,
            aspectService,
            summaryService,
            new ProductUrlNormalizerService(),
            persistence,
            firstMemoryCache,
            Microsoft.Extensions.Options.Options.Create(new AnalysisCacheOptions
            {
                Enabled = true,
                AbsoluteExpirationMinutes = 30,
                CacheKeyVersion = "v1"
            }));

        var serviceV2 = new ProductAnalysisService(
            reviewSource,
            sentimentService,
            aspectService,
            summaryService,
            new ProductUrlNormalizerService(),
            persistence,
            secondMemoryCache,
            Microsoft.Extensions.Options.Options.Create(new AnalysisCacheOptions
            {
                Enabled = true,
                AbsoluteExpirationMinutes = 30,
                CacheKeyVersion = "v1"
            }));

        await serviceV1.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = normalizedUrl
        });

        persistence.SetCacheUpdatedAt("v1", normalizedUrl, DateTime.UtcNow.AddHours(-2));

        var result = await serviceV2.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = normalizedUrl
        });

        Assert.Equal("Miss", result.CacheStatus);
        Assert.Equal(2, reviewSource.CallCount);
        Assert.Equal(2, sentimentService.CallCount);
        Assert.Equal(2, summaryService.CallCount);
    }

    [Fact]
    public async Task AnalyzeByUrlAsync_DoesNotCreateHistoryEntry_OnCacheHit()
    {
        var reviewSource = new CountingReviewSourceService();
        var sentimentService = new CountingReviewSentimentService();
        var aspectService = new StubAspectExtractionService();
        var summaryService = new CountingSummaryGenerationService();
        var persistence = new InMemoryProductAnalysisPersistence();

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());

        var service = new ProductAnalysisService(
            reviewSource,
            sentimentService,
            aspectService,
            summaryService,
            new ProductUrlNormalizerService(),
            persistence,
            memoryCache,
            Microsoft.Extensions.Options.Options.Create(new AnalysisCacheOptions
            {
                Enabled = true,
                AbsoluteExpirationMinutes = 30,
                CacheKeyVersion = "v1"
            }));

        var userId = Guid.NewGuid();

        await service.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-product-123456",
            UserId = userId
        });

        await service.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-product-123456",
            UserId = userId
        });

        Assert.Equal(1, persistence.HistoryEntryCount);
    }

    [Fact]
    public async Task AnalyzeByUrlAsync_ReturnsUserHistoryReport_OnRepeatedUserUrl()
    {
        var reviewSource = new CountingReviewSourceService();
        var sentimentService = new CountingReviewSentimentService();
        var aspectService = new StubAspectExtractionService();
        var summaryService = new CountingSummaryGenerationService();
        var persistence = new InMemoryProductAnalysisPersistence();

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());

        var service = new ProductAnalysisService(
            reviewSource,
            sentimentService,
            aspectService,
            summaryService,
            new ProductUrlNormalizerService(),
            persistence,
            memoryCache,
            Microsoft.Extensions.Options.Options.Create(new AnalysisCacheOptions
            {
                Enabled = true,
                AbsoluteExpirationMinutes = 30,
                CacheKeyVersion = "v1"
            }));

        var userId = Guid.NewGuid();
        var url = "https://www.mvideo.ru/products/test-product-123456";

        var first = await service.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = url,
            UserId = userId
        });

        var second = await service.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-product-123456/reviews?utm_source=test",
            UserId = userId
        });

        Assert.Equal("Miss", first.CacheStatus);
        Assert.Equal("History", second.CacheStatus);
        Assert.Equal(1, reviewSource.CallCount);
        Assert.Equal(1, sentimentService.CallCount);
        Assert.Equal(1, summaryService.CallCount);
        Assert.Equal(1, persistence.HistoryEntryCount);
    }

    [Fact]
    public async Task AnalyzeByUrlAsync_DeduplicatesEquivalentHistoryEntries()
    {
        var reviewSource = new CountingReviewSourceService();
        var sentimentService = new CountingReviewSentimentService();
        var aspectService = new StubAspectExtractionService();
        var summaryService = new CountingSummaryGenerationService();
        var persistence = new InMemoryProductAnalysisPersistence();

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());

        var service = new ProductAnalysisService(
            reviewSource,
            sentimentService,
            aspectService,
            summaryService,
            new ProductUrlNormalizerService(),
            persistence,
            memoryCache,
            Microsoft.Extensions.Options.Options.Create(new AnalysisCacheOptions
            {
                Enabled = true,
                AbsoluteExpirationMinutes = 30,
                CacheKeyVersion = "v1"
            }));

        var userId = Guid.NewGuid();
        var url = "https://www.mvideo.ru/products/test-product-123456";

        await service.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = url,
            UserId = userId
        });

        await service.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = url,
            UserId = userId,
            ForceRefresh = true
        });

        Assert.Equal(1, persistence.HistoryEntryCount);
    }

    private sealed class CountingReviewSourceService : IReviewSourceService
    {
        public int CallCount { get; private set; }

        public Task<ProductReviewSet> GetReviewsByUrlAsync(string url)
        {
            CallCount++;

            return Task.FromResult(new ProductReviewSet
            {
                ProductName = "Тестовый товар",
                Url = url,
                TotalReviewEntries = 1,
                Reviews =
                [
                    new Review
                    {
                        Text = "Плюсы Тихий",
                        Source = "mvideo"
                    }
                ]
            });
        }
    }

    private sealed class CountingReviewSentimentService : IReviewSentimentService
    {
        public int CallCount { get; private set; }

        public ReviewAnalysis Analyze(string reviewText)
        {
            CallCount++;

            return new ReviewAnalysis
            {
                Text = reviewText,
                Sentiment = SentimentLabel.Positive,
                Probability = 0.95f
            };
        }
    }

    private sealed class StubAspectExtractionService : IAspectExtractionService
    {
        public ProductAspectSummary Extract(IEnumerable<ReviewAnalysis> reviews)
        {
            return new ProductAspectSummary
            {
                Pros = ["тихий"]
            };
        }
    }

    private sealed class CountingSummaryGenerationService : ISummaryGenerationService
    {
        public int CallCount { get; private set; }

        public Task<SummaryGenerationResult> GenerateAsync(ProductAnalysisReport report, string fallbackSummary)
        {
            CallCount++;

            return Task.FromResult(new SummaryGenerationResult
            {
                Summary = fallbackSummary,
                Source = "RuleBasedFallback"
            });
        }
    }

    private sealed class InMemoryProductAnalysisPersistence : IProductAnalysisPersistence
    {
        private readonly Dictionary<string, (ProductAnalysisReport Report, DateTime UpdatedAtUtc)> _cache =
            new(StringComparer.Ordinal);
        private readonly List<(Guid UserId, string NormalizedUrl, ProductAnalysisReport Report)> _history = [];

        public int HistoryEntryCount => _history.Count;

        public Task<ProductAnalysisReport?> GetCachedReportAsync(
            string normalizedUrl,
            string cacheKeyVersion,
            DateTime minUpdatedAtUtc)
        {
            if (_cache.TryGetValue($"{cacheKeyVersion}::{normalizedUrl}", out var cached)
                && cached.UpdatedAtUtc >= minUpdatedAtUtc)
            {
                return Task.FromResult<ProductAnalysisReport?>(Clone(cached.Report));
            }

            return Task.FromResult<ProductAnalysisReport?>(null);
        }

        public Task SaveCachedReportAsync(string normalizedUrl, string cacheKeyVersion, ProductAnalysisReport report)
        {
            _cache[$"{cacheKeyVersion}::{normalizedUrl}"] = (Clone(report), DateTime.UtcNow);
            return Task.CompletedTask;
        }

        public Task AddHistoryEntryAsync(Guid userId, string normalizedUrl, ProductAnalysisReport report)
        {
            var historyReport = Clone(report);
            historyReport.CacheStatus = "History";

            var latest = _history.LastOrDefault(item =>
                item.UserId == userId
                && string.Equals(item.NormalizedUrl, normalizedUrl, StringComparison.Ordinal));

            if (latest.Report is not null && AreEquivalent(latest.Report, historyReport))
                return Task.CompletedTask;

            _history.Add((userId, normalizedUrl, historyReport));
            return Task.CompletedTask;
        }

        public Task<ProductAnalysisReport?> GetLatestHistoryReportByNormalizedUrlAsync(
            Guid userId,
            string normalizedUrl)
        {
            var match = _history
                .LastOrDefault(item =>
                    item.UserId == userId
                    && string.Equals(item.NormalizedUrl, normalizedUrl, StringComparison.Ordinal));

            return Task.FromResult(match.Report is null ? null : Clone(match.Report));
        }

        public Task<ProductAnalysisHistoryPage> GetHistoryAsync(
            Guid userId,
            string? productNameQuery,
            string sortBy,
            bool descending,
            int skip,
            int take)
        {
            return Task.FromResult(new ProductAnalysisHistoryPage
            {
                ProductNameQuery = productNameQuery ?? string.Empty,
                SortBy = sortBy,
                Descending = descending,
                Skip = skip,
                Take = take,
                TotalCount = 0,
                Items = []
            });
        }

        public Task<ProductAnalysisReport?> GetHistoryReportAsync(Guid userId, Guid historyEntryId)
        {
            return Task.FromResult<ProductAnalysisReport?>(null);
        }

        public Task<bool> DeleteHistoryEntryAsync(Guid userId, Guid historyEntryId)
        {
            return Task.FromResult(false);
        }

        public Task<int> ClearHistoryAsync(Guid userId, string? productNameQuery)
        {
            return Task.FromResult(0);
        }

        public Task<ProductAnalysisReport> ReanalyzeFromHistoryAsync(Guid userId, Guid historyEntryId)
        {
            throw new KeyNotFoundException("Сохраненный анализ не найден.");
        }

        public void SetCacheUpdatedAt(string cacheKeyVersion, string normalizedUrl, DateTime updatedAtUtc)
        {
            var key = $"{cacheKeyVersion}::{normalizedUrl}";
            if (_cache.TryGetValue(key, out var cached))
                _cache[key] = (cached.Report, updatedAtUtc);
        }

        private static ProductAnalysisReport Clone(ProductAnalysisReport report)
        {
            return new ProductAnalysisReport
            {
                ProductName = report.ProductName,
                Url = report.Url,
                TotalReviews = report.TotalReviews,
                ProcessedReviewsCount = report.ProcessedReviewsCount,
                PositiveCount = report.PositiveCount,
                NegativeCount = report.NegativeCount,
                UncertainCount = report.UncertainCount,
                SentimentScore = report.SentimentScore,
                Summary = report.Summary,
                SummarySource = report.SummarySource,
                CacheStatus = report.CacheStatus,
                AvailableStoresCount = report.AvailableStoresCount,
                Stores = report.Stores.ToList(),
                Reviews = report.Reviews.ToList(),
                AspectSummary = new ProductAspectSummary
                {
                    Pros = [.. report.AspectSummary.Pros],
                    Cons = [.. report.AspectSummary.Cons],
                    Controversial = [.. report.AspectSummary.Controversial],
                    Insights = [.. report.AspectSummary.Insights]
                }
            };
        }

        private static bool AreEquivalent(ProductAnalysisReport left, ProductAnalysisReport right)
        {
            return left.ProductName == right.ProductName
                   && left.Url == right.Url
                   && left.TotalReviews == right.TotalReviews
                   && left.ProcessedReviewsCount == right.ProcessedReviewsCount
                   && left.PositiveCount == right.PositiveCount
                   && left.NegativeCount == right.NegativeCount
                   && left.UncertainCount == right.UncertainCount
                   && Math.Abs(left.SentimentScore - right.SentimentScore) < 0.001
                   && left.Summary == right.Summary
                   && left.SummarySource == right.SummarySource;
        }
    }
}
