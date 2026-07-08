using Microsoft.Extensions.Caching.Memory;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Models.ML;
using ReviewInsight.Application.Options;
using ReviewInsight.Application.Services;
using ReviewInsight.Infrastructure.Services;
using ReviewInsight.Application.Services.Interfaces;

namespace SentimentApi.Tests;

public sealed class ProductAnalysisServiceAcceptanceTests
{
    [Fact]
    public async Task AnalyzeByUrlAsync_BuildsExpectedReport_ForMixedMvideoReviews()
    {
        var reviewSource = new StubReviewSourceService(new ProductReviewSet
        {
            ProductName = "Холодильник LG GC-B509SECL",
            Url = "https://www.mvideo.ru/products/holodilnik-lg-gc-b509secl-20000001/reviews",
            TotalReviewEntries = 5,
            Reviews =
            [
                new Review { Text = "Плюсы Тихий компрессор и яркий экран управления", Source = "mvideo" },
                new Review { Text = "Минусы Маркий корпус и батарея индикации слабая", Source = "mvideo" },
                new Review { Text = "Комментарий Экран хороший, но корпус быстро пачкается", Source = "mvideo" }
            ]
        });

        var sentimentService = new StubReviewSentimentService(
            new Dictionary<string, ReviewAnalysis>(StringComparer.Ordinal)
            {
                ["Плюсы Тихий компрессор и яркий экран управления"] = new()
                {
                    Text = "Плюсы Тихий компрессор и яркий экран управления",
                    Sentiment = SentimentLabel.Positive,
                    Probability = 0.98f
                },
                ["Минусы Маркий корпус и батарея индикации слабая"] = new()
                {
                    Text = "Минусы Маркий корпус и батарея индикации слабая",
                    Sentiment = SentimentLabel.Negative,
                    Probability = 0.96f
                },
                ["Комментарий Экран хороший, но корпус быстро пачкается"] = new()
                {
                    Text = "Комментарий Экран хороший, но корпус быстро пачкается",
                    Sentiment = SentimentLabel.Uncertain,
                    Probability = 0.55f
                }
            });

        var aspectService = new StubAspectExtractionService(new ProductAspectSummary
        {
            Pros = ["экран", "шум"],
            Cons = ["батарея"],
            Controversial = ["сборка"],
            Insights =
            [
                new ProductAspectInsight
                {
                    Aspect = "экран",
                    PositiveMentions = 2,
                    NegativeMentions = 0,
                    TotalMentions = 2,
                    PositiveShare = 100,
                    NegativeShare = 0,
                    DominantSentiment = "Positive",
                    PositiveExamples = ["Яркий экран управления"]
                },
                new ProductAspectInsight
                {
                    Aspect = "сборка",
                    PositiveMentions = 1,
                    NegativeMentions = 1,
                    TotalMentions = 2,
                    PositiveShare = 50,
                    NegativeShare = 50,
                    DominantSentiment = "Mixed",
                    PositiveExamples = ["Корпус выглядит добротно"],
                    NegativeExamples = ["Корпус быстро пачкается"]
                },
                new ProductAspectInsight
                {
                    Aspect = "батарея",
                    PositiveMentions = 0,
                    NegativeMentions = 1,
                    TotalMentions = 1,
                    PositiveShare = 0,
                    NegativeShare = 100,
                    DominantSentiment = "Negative",
                    NegativeExamples = ["Батарея индикации слабая"]
                }
            ]
        });

        var summaryService = new StubSummaryGenerationService((report, fallback) => new SummaryGenerationResult
        {
            Summary = fallback,
            Source = "RuleBasedFallback"
        });

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());

        var service = CreateService(
            reviewSource,
            sentimentService,
            aspectService,
            summaryService,
            memoryCache);

        var result = await service.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/holodilnik-lg-gc-b509secl-20000001"
        });

        Assert.Equal("Холодильник LG GC-B509SECL", result.ProductName);
        Assert.Equal(5, result.TotalReviews);
        Assert.Equal(3, result.ProcessedReviewsCount);
        Assert.Equal(1, result.PositiveCount);
        Assert.Equal(1, result.NegativeCount);
        Assert.Equal(1, result.UncertainCount);
        Assert.Equal(33.33, result.SentimentScore);
        Assert.Equal("RuleBasedFallback", result.SummarySource);
        Assert.Equal("Miss", result.CacheStatus);
        Assert.Equal(["экран", "шум"], result.AspectSummary.Pros);
        Assert.Equal(["батарея"], result.AspectSummary.Cons);
        Assert.Equal(["сборка"], result.AspectSummary.Controversial);
        Assert.Equal(3, result.Reviews.Count);
        Assert.Contains("На странице найдено 5 отзывов, из них текстовых для анализа: 3.", result.Summary);
        Assert.Contains("К основным плюсам относят: экран, шум.", result.Summary);
        Assert.Contains("К основным минусам относят: батарея.", result.Summary);
        Assert.Contains("Спорные характеристики: сборка.", result.Summary);
    }

    [Fact]
    public async Task AnalyzeByUrlAsync_UsesGeneratedSummary_WhenSummaryServiceReturnsBetterResult()
    {
        var reviewSource = new StubReviewSourceService(new ProductReviewSet
        {
            ProductName = "Смартфон Test X",
            Url = "https://www.mvideo.ru/products/test-x-100/reviews",
            TotalReviewEntries = 2,
            Reviews =
            [
                new Review { Text = "Плюсы Яркий экран", Source = "mvideo" },
                new Review { Text = "Минусы Батарея слабая", Source = "mvideo" }
            ]
        });

        var sentimentService = new StubReviewSentimentService(
            new Dictionary<string, ReviewAnalysis>(StringComparer.Ordinal)
            {
                ["Плюсы Яркий экран"] = new()
                {
                    Text = "Плюсы Яркий экран",
                    Sentiment = SentimentLabel.Positive,
                    Probability = 0.9f
                },
                ["Минусы Батарея слабая"] = new()
                {
                    Text = "Минусы Батарея слабая",
                    Sentiment = SentimentLabel.Negative,
                    Probability = 0.9f
                }
            });

        var aspectService = new StubAspectExtractionService(new ProductAspectSummary
        {
            Pros = ["экран"],
            Cons = ["батарея"]
        });

        var summaryService = new StubSummaryGenerationService((report, fallback) => new SummaryGenerationResult
        {
            Summary = "Смартфон хвалят за экран, но чаще критикуют за слабую батарею.",
            Source = "Ollama"
        });

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());

        var service = CreateService(
            reviewSource,
            sentimentService,
            aspectService,
            summaryService,
            memoryCache);

        var result = await service.AnalyzeByUrlAsync(new ProductAnalysisRequest
        {
            Url = "https://www.mvideo.ru/products/test-x-100"
        });

        Assert.Equal("Ollama", result.SummarySource);
        Assert.Equal("Miss", result.CacheStatus);
        Assert.Equal("Смартфон хвалят за экран, но чаще критикуют за слабую батарею.", result.Summary);
    }

    private static ProductAnalysisService CreateService(
        IReviewSourceService reviewSourceService,
        IReviewSentimentService reviewSentimentService,
        IAspectExtractionService aspectExtractionService,
        ISummaryGenerationService summaryGenerationService,
        IMemoryCache memoryCache)
    {
        return new ProductAnalysisService(
            reviewSourceService,
            reviewSentimentService,
            aspectExtractionService,
            summaryGenerationService,
            new ProductUrlNormalizerService(),
            new InMemoryProductAnalysisPersistence(),
            memoryCache,
            Microsoft.Extensions.Options.Options.Create(new AnalysisCacheOptions
            {
                Enabled = false,
                AbsoluteExpirationMinutes = 30
            }));
    }

    private sealed class StubReviewSourceService : IReviewSourceService
    {
        private readonly ProductReviewSet _result;

        public StubReviewSourceService(ProductReviewSet result)
        {
            _result = result;
        }

        public Task<ProductReviewSet> GetReviewsByUrlAsync(string url)
        {
            return Task.FromResult(_result);
        }
    }

    private sealed class StubReviewSentimentService : IReviewSentimentService
    {
        private readonly IReadOnlyDictionary<string, ReviewAnalysis> _results;

        public StubReviewSentimentService(IReadOnlyDictionary<string, ReviewAnalysis> results)
        {
            _results = results;
        }

        public ReviewAnalysis Analyze(string reviewText)
        {
            if (_results.TryGetValue(reviewText, out var result))
                return result;

            throw new InvalidOperationException($"Для текста нет тестового sentiment result: {reviewText}");
        }
    }

    private sealed class StubAspectExtractionService : IAspectExtractionService
    {
        private readonly ProductAspectSummary _result;

        public StubAspectExtractionService(ProductAspectSummary result)
        {
            _result = result;
        }

        public ProductAspectSummary Extract(IEnumerable<ReviewAnalysis> reviews)
        {
            return _result;
        }
    }

    private sealed class StubSummaryGenerationService : ISummaryGenerationService
    {
        private readonly Func<ProductAnalysisReport, string, SummaryGenerationResult> _resultFactory;

        public StubSummaryGenerationService(Func<ProductAnalysisReport, string, SummaryGenerationResult> resultFactory)
        {
            _resultFactory = resultFactory;
        }

        public Task<SummaryGenerationResult> GenerateAsync(ProductAnalysisReport report, string fallbackSummary)
        {
            return Task.FromResult(_resultFactory(report, fallbackSummary));
        }
    }

    private sealed class InMemoryProductAnalysisPersistence : IProductAnalysisPersistence
    {
        public Task<ProductAnalysisReport?> GetCachedReportAsync(
            string normalizedUrl,
            string cacheKeyVersion,
            DateTime minUpdatedAtUtc)
        {
            return Task.FromResult<ProductAnalysisReport?>(null);
        }

        public Task SaveCachedReportAsync(string normalizedUrl, string cacheKeyVersion, ProductAnalysisReport report)
        {
            return Task.CompletedTask;
        }

        public Task AddHistoryEntryAsync(Guid userId, string normalizedUrl, ProductAnalysisReport report)
        {
            return Task.CompletedTask;
        }

        public Task<ProductAnalysisReport?> GetLatestHistoryReportByNormalizedUrlAsync(
            Guid userId,
            string normalizedUrl)
        {
            return Task.FromResult<ProductAnalysisReport?>(null);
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
    }
}
