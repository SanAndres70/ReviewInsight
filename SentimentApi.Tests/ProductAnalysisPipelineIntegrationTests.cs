using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using ReviewInsight.Application.Models.Domain;
using SentimentApi.Models.DTO;
using ReviewInsight.Application.Models.ML;
using ReviewInsight.Application.Services.Interfaces;

namespace SentimentApi.Tests;

public sealed class ProductAnalysisPipelineIntegrationTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task AnalyzeByUrl_UsesRealPipelineAndReturnsAssembledResult()
    {
        var reviewSource = new StubReviewSourceService(new ProductReviewSet
        {
            ProductName = "Смартфон Test X",
            Url = "https://www.mvideo.ru/products/test-x-100/reviews",
            TotalReviewEntries = 4,
            AvailableStoresCount = 2,
            Stores =
            [
                new StoreAvailability
                {
                    StoreId = "S018",
                    Name = "м. «Алексеевская»",
                    Address = "Москва, пр-т Мира, д. 91, к. 1",
                    Metro = "Алексеевская",
                    OpeningHours = "Круглосуточно",
                    StoreUrl = "https://www.mvideo.ru/shops/S018",
                    MapQuery = "М.Видео, Москва, пр-т Мира, д. 91, к. 1, Алексеевская",
                    AvailabilityType = "SHOP",
                    EarliestPickupDate = "2026-04-24",
                    IsOpen24Hours = true
                }
            ],
            Reviews =
            [
                new Review
                {
                    Text = "Плюсы Яркий экран и удобная настройка",
                    Source = "mvideo"
                },
                new Review
                {
                    Text = "Минусы Слабая батарея и маркий корпус",
                    Source = "mvideo"
                }
            ]
        });

        var sentimentService = new StubReviewSentimentService(new Dictionary<string, ReviewAnalysis>(StringComparer.Ordinal)
        {
            ["Плюсы Яркий экран и удобная настройка"] = new()
            {
                Text = "Плюсы Яркий экран и удобная настройка",
                Sentiment = SentimentLabel.Positive,
                Probability = 0.98f
            },
            ["Минусы Слабая батарея и маркий корпус"] = new()
            {
                Text = "Минусы Слабая батарея и маркий корпус",
                Sentiment = SentimentLabel.Negative,
                Probability = 0.97f
            }
        });

        var summaryService = new StubSummaryGenerationService((report, fallbackSummary) => new SummaryGenerationResult
        {
            Summary = fallbackSummary,
            Source = "RuleBasedFallback"
        });

        await using var factory = new PipelineApplicationFactory(reviewSource, sentimentService, summaryService);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken());

        var response = await client.PostAsJsonAsync(
            "/api/product/analyze-by-url",
            new AnalyzeProductByUrlRequest
            {
                Url = "https://www.mvideo.ru/products/test-x-100"
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ProductAnalysisResult>(JsonOptions);

        Assert.NotNull(payload);
        Assert.Equal("Смартфон Test X", payload.ProductName);
        Assert.Equal(4, payload.TotalReviews);
        Assert.Equal(2, payload.ProcessedReviewsCount);
        Assert.Equal(1, payload.PositiveCount);
        Assert.Equal(1, payload.NegativeCount);
        Assert.Equal(0, payload.UncertainCount);
        Assert.Equal(50, payload.SentimentScore);
        Assert.Equal("RuleBasedFallback", payload.SummarySource);
        Assert.Equal("Miss", payload.CacheStatus);
        Assert.Equal(2, payload.AvailableStoresCount);
        Assert.Single(payload.Stores);
        Assert.Equal("м. «Алексеевская»", payload.Stores[0].Name);
        Assert.Equal(["настройка", "экран"], payload.Pros);
        Assert.Equal(["батарея", "сборка"], payload.Cons);
        Assert.Empty(payload.Controversial);
        Assert.True(payload.AspectInsights.Count >= 4);
        Assert.Contains("На странице найдено 4 отзывов, из них текстовых для анализа: 2.", payload.Summary);
        Assert.Contains("К основным плюсам относят: настройка, экран.", payload.Summary);
        Assert.Contains("К основным минусам относят: батарея, сборка.", payload.Summary);
        Assert.Equal(2, payload.Reviews.Count);
    }

    [Fact]
    public async Task AnalyzeByUrl_MapsSourceException_WithRealConfiguredPipeline()
    {
        var reviewSource = new FailingReviewSourceService(new HttpRequestException("M.Video BFF недоступен"));
        var sentimentService = new StubReviewSentimentService(new Dictionary<string, ReviewAnalysis>());
        var summaryService = new StubSummaryGenerationService((report, fallbackSummary) => new SummaryGenerationResult
        {
            Summary = fallbackSummary,
            Source = "RuleBasedFallback"
        });

        await using var factory = new PipelineApplicationFactory(reviewSource, sentimentService, summaryService);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken());

        var response = await client.PostAsJsonAsync(
            "/api/product/analyze-by-url",
            new AnalyzeProductByUrlRequest
            {
                Url = "https://www.mvideo.ru/products/test-x-100"
            });

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ProblemDetailsResponse>(JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal("Ошибка внешнего источника отзывов", payload.Title);
        Assert.Equal("M.Video BFF недоступен", payload.Detail);
    }

    [Fact]
    public async Task AnalyzeByUrl_UsesConfiguredMemoryCache_OnRepeatedRequests()
    {
        var reviewSource = new CountingReviewSourceService(new ProductReviewSet
        {
            ProductName = "Смартфон Cache Test",
            Url = "https://www.mvideo.ru/products/cache-test-100/reviews",
            TotalReviewEntries = 3,
            Reviews =
            [
                new Review
                {
                    Text = "Плюсы Яркий экран",
                    Source = "mvideo"
                }
            ]
        });

        var sentimentService = new CountingReviewSentimentService(new Dictionary<string, ReviewAnalysis>(StringComparer.Ordinal)
        {
            ["Плюсы Яркий экран"] = new()
            {
                Text = "Плюсы Яркий экран",
                Sentiment = SentimentLabel.Positive,
                Probability = 0.99f
            }
        });

        var summaryService = new CountingSummaryGenerationService((report, fallbackSummary) => new SummaryGenerationResult
        {
            Summary = fallbackSummary,
            Source = "RuleBasedFallback"
        });

        await using var factory = new PipelineApplicationFactory(reviewSource, sentimentService, summaryService);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken());

        var request = new AnalyzeProductByUrlRequest
        {
            Url = "https://www.mvideo.ru/products/cache-test-100"
        };

        var firstResponse = await client.PostAsJsonAsync("/api/product/analyze-by-url", request);
        var secondResponse = await client.PostAsJsonAsync("/api/product/analyze-by-url", request);

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        var secondPayload = await secondResponse.Content.ReadFromJsonAsync<ProductAnalysisResult>(JsonOptions);
        Assert.NotNull(secondPayload);
        Assert.Equal("History", secondPayload.CacheStatus);
        Assert.Equal(1, reviewSource.CallCount);
        Assert.Equal(1, sentimentService.CallCount);
        Assert.Equal(1, summaryService.CallCount);
    }

    [Fact]
    public async Task AnalyzeByUrl_BypassesConfiguredMemoryCache_WhenForceRefreshIsTrue()
    {
        var reviewSource = new CountingReviewSourceService(new ProductReviewSet
        {
            ProductName = "Смартфон Cache Refresh Test",
            Url = "https://www.mvideo.ru/products/cache-refresh-test-100/reviews",
            TotalReviewEntries = 1,
            Reviews =
            [
                new Review
                {
                    Text = "Плюсы Яркий экран",
                    Source = "mvideo"
                }
            ]
        });

        var sentimentService = new CountingReviewSentimentService(new Dictionary<string, ReviewAnalysis>(StringComparer.Ordinal)
        {
            ["Плюсы Яркий экран"] = new()
            {
                Text = "Плюсы Яркий экран",
                Sentiment = SentimentLabel.Positive,
                Probability = 0.99f
            }
        });

        var summaryService = new CountingSummaryGenerationService((report, fallbackSummary) => new SummaryGenerationResult
        {
            Summary = fallbackSummary,
            Source = "RuleBasedFallback"
        });

        await using var factory = new PipelineApplicationFactory(reviewSource, sentimentService, summaryService);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken());

        await client.PostAsJsonAsync("/api/product/analyze-by-url", new AnalyzeProductByUrlRequest
        {
            Url = "https://www.mvideo.ru/products/cache-refresh-test-100"
        });

        var refreshResponse = await client.PostAsJsonAsync("/api/product/analyze-by-url", new AnalyzeProductByUrlRequest
        {
            Url = "https://www.mvideo.ru/products/cache-refresh-test-100",
            ForceRefresh = true
        });

        var refreshPayload = await refreshResponse.Content.ReadFromJsonAsync<ProductAnalysisResult>(JsonOptions);
        Assert.NotNull(refreshPayload);
        Assert.Equal("Bypass", refreshPayload.CacheStatus);
        Assert.Equal(2, reviewSource.CallCount);
        Assert.Equal(2, sentimentService.CallCount);
        Assert.Equal(2, summaryService.CallCount);
    }

    [Fact]
    public async Task GetHistory_ReturnsPersistedEntriesForCurrentUser()
    {
        var reviewSource = new StubReviewSourceService(new ProductReviewSet
        {
            ProductName = "Смартфон History Test",
            Url = "https://www.mvideo.ru/products/history-test-100/reviews",
            TotalReviewEntries = 2,
            Reviews =
            [
                new Review
                {
                    Text = "Плюсы Яркий экран",
                    Source = "mvideo"
                }
            ]
        });

        var sentimentService = new StubReviewSentimentService(new Dictionary<string, ReviewAnalysis>(StringComparer.Ordinal)
        {
            ["Плюсы Яркий экран"] = new()
            {
                Text = "Плюсы Яркий экран",
                Sentiment = SentimentLabel.Positive,
                Probability = 0.99f
            }
        });

        var summaryService = new StubSummaryGenerationService((report, fallbackSummary) => new SummaryGenerationResult
        {
            Summary = fallbackSummary,
            Source = "RuleBasedFallback"
        });

        var persistence = new InMemoryProductAnalysisPersistence();
        var userId = Guid.NewGuid();

        await using var factory = new PipelineApplicationFactory(reviewSource, sentimentService, summaryService, persistence);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        var analyzeResponse = await client.PostAsJsonAsync("/api/product/analyze-by-url", new AnalyzeProductByUrlRequest
        {
            Url = "https://www.mvideo.ru/products/history-test-100"
        });

        Assert.Equal(HttpStatusCode.OK, analyzeResponse.StatusCode);

        var historyResponse = await client.GetAsync("/api/product/history");
        Assert.Equal(HttpStatusCode.OK, historyResponse.StatusCode);

        var history = await historyResponse.Content.ReadFromJsonAsync<ProductAnalysisHistoryPageDto>(JsonOptions);
        Assert.NotNull(history);
        Assert.Equal(1, history.TotalCount);
        Assert.Single(history.Items);
        Assert.Equal("Смартфон History Test", history.Items[0].ProductName);
    }

    [Fact]
    public async Task GetHistory_AppliesProductNameFilter()
    {
        var userId = Guid.NewGuid();
        var persistence = new InMemoryProductAnalysisPersistence();

        await persistence.AddHistoryEntryAsync(userId, "https://www.mvideo.ru/products/phone-100", new ProductAnalysisReport
        {
            ProductName = "Смартфон Alpha",
            Url = "https://www.mvideo.ru/products/phone-100/reviews",
            Summary = "Итог по смартфону.",
            SummarySource = "RuleBasedFallback"
        });

        await persistence.AddHistoryEntryAsync(userId, "https://www.mvideo.ru/products/fridge-100", new ProductAnalysisReport
        {
            ProductName = "Холодильник Beta",
            Url = "https://www.mvideo.ru/products/fridge-100/reviews",
            Summary = "Итог по холодильнику.",
            SummarySource = "RuleBasedFallback"
        });

        await using var factory = new PipelineApplicationFactory(
            new StubReviewSourceService(new ProductReviewSet()),
            new StubReviewSentimentService(new Dictionary<string, ReviewAnalysis>()),
            new StubSummaryGenerationService((report, fallbackSummary) => new SummaryGenerationResult
            {
                Summary = fallbackSummary,
                Source = "RuleBasedFallback"
            }),
            persistence);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        var response = await client.GetAsync("/api/product/history?productName=%D1%81%D0%BC%D0%B0%D1%80%D1%82");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ProductAnalysisHistoryPageDto>(JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal("смарт", payload.ProductNameQuery);
        Assert.Equal(1, payload.TotalCount);
        Assert.Single(payload.Items);
        Assert.Equal("Смартфон Alpha", payload.Items[0].ProductName);
    }

    [Fact]
    public async Task GetHistory_AppliesSortingBySentimentScore()
    {
        var userId = Guid.NewGuid();
        var persistence = new InMemoryProductAnalysisPersistence();

        await persistence.AddHistoryEntryAsync(userId, "https://www.mvideo.ru/products/a", new ProductAnalysisReport
        {
            ProductName = "Товар A",
            Url = "https://www.mvideo.ru/products/a/reviews",
            Summary = "A",
            SummarySource = "RuleBasedFallback",
            SentimentScore = 10
        });

        await persistence.AddHistoryEntryAsync(userId, "https://www.mvideo.ru/products/b", new ProductAnalysisReport
        {
            ProductName = "Товар B",
            Url = "https://www.mvideo.ru/products/b/reviews",
            Summary = "B",
            SummarySource = "RuleBasedFallback",
            SentimentScore = 90
        });

        await using var factory = new PipelineApplicationFactory(
            new StubReviewSourceService(new ProductReviewSet()),
            new StubReviewSentimentService(new Dictionary<string, ReviewAnalysis>()),
            new StubSummaryGenerationService((report, fallbackSummary) => new SummaryGenerationResult
            {
                Summary = fallbackSummary,
                Source = "RuleBasedFallback"
            }),
            persistence);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        var response = await client.GetAsync("/api/product/history?sortBy=sentimentScore&descending=true");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ProductAnalysisHistoryPageDto>(JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal("sentimentScore", payload.SortBy);
        Assert.Equal("Товар B", payload.Items[0].ProductName);
    }

    [Fact]
    public async Task GetHistoryReport_ReturnsPersistedFullReportForCurrentUser()
    {
        var reviewSource = new StubReviewSourceService(new ProductReviewSet
        {
            ProductName = "Смартфон History Detail Test",
            Url = "https://www.mvideo.ru/products/history-detail-test-100/reviews",
            TotalReviewEntries = 2,
            Reviews =
            [
                new Review
                {
                    Text = "Плюсы Яркий экран",
                    Source = "mvideo"
                }
            ]
        });

        var sentimentService = new StubReviewSentimentService(new Dictionary<string, ReviewAnalysis>(StringComparer.Ordinal)
        {
            ["Плюсы Яркий экран"] = new()
            {
                Text = "Плюсы Яркий экран",
                Sentiment = SentimentLabel.Positive,
                Probability = 0.99f
            }
        });

        var summaryService = new StubSummaryGenerationService((report, fallbackSummary) => new SummaryGenerationResult
        {
            Summary = fallbackSummary,
            Source = "RuleBasedFallback"
        });

        var persistence = new InMemoryProductAnalysisPersistence();
        var userId = Guid.NewGuid();

        await using var factory = new PipelineApplicationFactory(reviewSource, sentimentService, summaryService, persistence);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        var analyzeResponse = await client.PostAsJsonAsync("/api/product/analyze-by-url", new AnalyzeProductByUrlRequest
        {
            Url = "https://www.mvideo.ru/products/history-detail-test-100"
        });

        Assert.Equal(HttpStatusCode.OK, analyzeResponse.StatusCode);

        var historyResponse = await client.GetAsync("/api/product/history");
        var history = await historyResponse.Content.ReadFromJsonAsync<ProductAnalysisHistoryPageDto>(JsonOptions);
        Assert.NotNull(history);
        Assert.Single(history.Items);

        var detailResponse = await client.GetAsync($"/api/product/history/{history.Items[0].Id}");
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);

        var detail = await detailResponse.Content.ReadFromJsonAsync<ProductAnalysisResult>(JsonOptions);
        Assert.NotNull(detail);
        Assert.Equal("Смартфон History Detail Test", detail.ProductName);
        Assert.Equal("History", detail.CacheStatus);
    }

    [Fact]
    public async Task DeleteHistoryEntry_RemovesOnlyCurrentUsersEntry()
    {
        var reviewSource = new StubReviewSourceService(new ProductReviewSet
        {
            ProductName = "Смартфон Delete History Test",
            Url = "https://www.mvideo.ru/products/delete-history-test-100/reviews",
            TotalReviewEntries = 2,
            Reviews =
            [
                new Review
                {
                    Text = "Плюсы Яркий экран",
                    Source = "mvideo"
                }
            ]
        });

        var sentimentService = new StubReviewSentimentService(new Dictionary<string, ReviewAnalysis>(StringComparer.Ordinal)
        {
            ["Плюсы Яркий экран"] = new()
            {
                Text = "Плюсы Яркий экран",
                Sentiment = SentimentLabel.Positive,
                Probability = 0.99f
            }
        });

        var summaryService = new StubSummaryGenerationService((report, fallbackSummary) => new SummaryGenerationResult
        {
            Summary = fallbackSummary,
            Source = "RuleBasedFallback"
        });

        var persistence = new InMemoryProductAnalysisPersistence();
        var userId = Guid.NewGuid();

        await using var factory = new PipelineApplicationFactory(reviewSource, sentimentService, summaryService, persistence);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        await client.PostAsJsonAsync("/api/product/analyze-by-url", new AnalyzeProductByUrlRequest
        {
            Url = "https://www.mvideo.ru/products/delete-history-test-100"
        });

        var historyResponse = await client.GetAsync("/api/product/history");
        var history = await historyResponse.Content.ReadFromJsonAsync<ProductAnalysisHistoryPageDto>(JsonOptions);
        Assert.NotNull(history);
        Assert.Single(history.Items);

        var deleteResponse = await client.DeleteAsync($"/api/product/history/{history.Items[0].Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var afterDeleteResponse = await client.GetAsync("/api/product/history");
        var afterDelete = await afterDeleteResponse.Content.ReadFromJsonAsync<ProductAnalysisHistoryPageDto>(JsonOptions);
        Assert.NotNull(afterDelete);
        Assert.Empty(afterDelete.Items);
        Assert.Equal(0, afterDelete.TotalCount);
    }

    [Fact]
    public async Task ClearHistory_RemovesAllCurrentUsersEntries()
    {
        var reviewSource = new StubReviewSourceService(new ProductReviewSet
        {
            ProductName = "Смартфон Clear History Test",
            Url = "https://www.mvideo.ru/products/clear-history-test-100/reviews",
            TotalReviewEntries = 1,
            Reviews =
            [
                new Review
                {
                    Text = "Плюсы Яркий экран",
                    Source = "mvideo"
                }
            ]
        });

        var sentimentService = new StubReviewSentimentService(new Dictionary<string, ReviewAnalysis>(StringComparer.Ordinal)
        {
            ["Плюсы Яркий экран"] = new()
            {
                Text = "Плюсы Яркий экран",
                Sentiment = SentimentLabel.Positive,
                Probability = 0.99f
            }
        });

        var summaryService = new StubSummaryGenerationService((report, fallbackSummary) => new SummaryGenerationResult
        {
            Summary = fallbackSummary,
            Source = "RuleBasedFallback"
        });

        var persistence = new InMemoryProductAnalysisPersistence();
        var userId = Guid.NewGuid();

        await using var factory = new PipelineApplicationFactory(reviewSource, sentimentService, summaryService, persistence);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        await client.PostAsJsonAsync("/api/product/analyze-by-url", new AnalyzeProductByUrlRequest
        {
            Url = "https://www.mvideo.ru/products/clear-history-test-100"
        });

        var deleteResponse = await client.DeleteAsync("/api/product/history");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var historyResponse = await client.GetAsync("/api/product/history");
        var history = await historyResponse.Content.ReadFromJsonAsync<ProductAnalysisHistoryPageDto>(JsonOptions);
        Assert.NotNull(history);
        Assert.Empty(history.Items);
        Assert.Equal(0, history.TotalCount);
    }

    [Fact]
    public async Task ClearHistory_WithProductNameFilter_RemovesOnlyMatchingEntries()
    {
        var userId = Guid.NewGuid();
        var persistence = new InMemoryProductAnalysisPersistence();

        await persistence.AddHistoryEntryAsync(userId, "https://www.mvideo.ru/products/phone", new ProductAnalysisReport
        {
            ProductName = "Смартфон Filtered Clear",
            Url = "https://www.mvideo.ru/products/phone/reviews",
            Summary = "Phone",
            SummarySource = "RuleBasedFallback"
        });

        await persistence.AddHistoryEntryAsync(userId, "https://www.mvideo.ru/products/fridge", new ProductAnalysisReport
        {
            ProductName = "Холодильник Keep",
            Url = "https://www.mvideo.ru/products/fridge/reviews",
            Summary = "Fridge",
            SummarySource = "RuleBasedFallback"
        });

        await using var factory = new PipelineApplicationFactory(
            new StubReviewSourceService(new ProductReviewSet()),
            new StubReviewSentimentService(new Dictionary<string, ReviewAnalysis>()),
            new StubSummaryGenerationService((report, fallbackSummary) => new SummaryGenerationResult
            {
                Summary = fallbackSummary,
                Source = "RuleBasedFallback"
            }),
            persistence);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        var deleteResponse = await client.DeleteAsync("/api/product/history?productName=%D1%81%D0%BC%D0%B0%D1%80%D1%82");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var historyResponse = await client.GetAsync("/api/product/history");
        var history = await historyResponse.Content.ReadFromJsonAsync<ProductAnalysisHistoryPageDto>(JsonOptions);
        Assert.NotNull(history);
        Assert.Single(history.Items);
        Assert.Equal("Холодильник Keep", history.Items[0].ProductName);
    }

    [Fact]
    public async Task ReanalyzeHistoryEntry_RerunsPipelineWithForceRefresh()
    {
        var reviewSource = new CountingReviewSourceService(new ProductReviewSet
        {
            ProductName = "Смартфон Reanalyze Test",
            Url = "https://www.mvideo.ru/products/reanalyze-test/reviews",
            TotalReviewEntries = 1,
            Reviews =
            [
                new Review
                {
                    Text = "Плюсы Яркий экран",
                    Source = "mvideo"
                }
            ]
        });

        var sentimentService = new CountingReviewSentimentService(new Dictionary<string, ReviewAnalysis>(StringComparer.Ordinal)
        {
            ["Плюсы Яркий экран"] = new()
            {
                Text = "Плюсы Яркий экран",
                Sentiment = SentimentLabel.Positive,
                Probability = 0.99f
            }
        });

        var summaryService = new CountingSummaryGenerationService((report, fallbackSummary) => new SummaryGenerationResult
        {
            Summary = fallbackSummary,
            Source = "RuleBasedFallback"
        });

        var persistence = new InMemoryProductAnalysisPersistence();
        var userId = Guid.NewGuid();

        await using var factory = new PipelineApplicationFactory(reviewSource, sentimentService, summaryService, persistence);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        var analyzeResponse = await client.PostAsJsonAsync("/api/product/analyze-by-url", new AnalyzeProductByUrlRequest
        {
            Url = "https://www.mvideo.ru/products/reanalyze-test"
        });
        Assert.Equal(HttpStatusCode.OK, analyzeResponse.StatusCode);

        var historyResponse = await client.GetAsync("/api/product/history");
        var history = await historyResponse.Content.ReadFromJsonAsync<ProductAnalysisHistoryPageDto>(JsonOptions);
        Assert.NotNull(history);
        Assert.Single(history.Items);

        var reanalyzeResponse = await client.PostAsync($"/api/product/history/{history.Items[0].Id}/reanalyze", null);
        Assert.Equal(HttpStatusCode.OK, reanalyzeResponse.StatusCode);

        var payload = await reanalyzeResponse.Content.ReadFromJsonAsync<ProductAnalysisResult>(JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal("Bypass", payload.CacheStatus);
        Assert.Equal(2, reviewSource.CallCount);
        Assert.Equal(2, sentimentService.CallCount);
        Assert.Equal(2, summaryService.CallCount);
    }

    private sealed class PipelineApplicationFactory : WebApplicationFactory<Program>
    {
        private readonly IReviewSourceService _reviewSourceService;
        private readonly IReviewSentimentService _reviewSentimentService;
        private readonly ISummaryGenerationService _summaryGenerationService;
        private readonly IProductAnalysisPersistence _productAnalysisPersistence;

        public PipelineApplicationFactory(
            IReviewSourceService reviewSourceService,
            IReviewSentimentService reviewSentimentService,
            ISummaryGenerationService summaryGenerationService,
            IProductAnalysisPersistence? productAnalysisPersistence = null)
        {
            _reviewSourceService = reviewSourceService;
            _reviewSentimentService = reviewSentimentService;
            _summaryGenerationService = summaryGenerationService;
            _productAnalysisPersistence = productAnalysisPersistence ?? new InMemoryProductAnalysisPersistence();
        }

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            builder.UseSetting("DisableLocalConfiguration", "true");
            builder.UseSetting("Jwt:SigningKey", "test-signing-key-1234567890-abcdef1234567890");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IReviewSourceService>();
                services.RemoveAll<IReviewSentimentService>();
                services.RemoveAll<ISummaryGenerationService>();
                services.RemoveAll<IProductAnalysisPersistence>();

                services.AddScoped(_ => _reviewSourceService);
                services.AddSingleton(_ => _reviewSentimentService);
                services.AddScoped(_ => _summaryGenerationService);
                services.AddScoped(_ => _productAnalysisPersistence);
            });
        }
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

    private sealed class CountingReviewSourceService : IReviewSourceService
    {
        private readonly ProductReviewSet _result;

        public CountingReviewSourceService(ProductReviewSet result)
        {
            _result = result;
        }

        public int CallCount { get; private set; }

        public Task<ProductReviewSet> GetReviewsByUrlAsync(string url)
        {
            CallCount++;
            return Task.FromResult(_result);
        }
    }

    private sealed class FailingReviewSourceService : IReviewSourceService
    {
        private readonly Exception _exception;

        public FailingReviewSourceService(Exception exception)
        {
            _exception = exception;
        }

        public Task<ProductReviewSet> GetReviewsByUrlAsync(string url)
        {
            throw _exception;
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

            throw new InvalidOperationException($"Нет тестового sentiment result для текста: {reviewText}");
        }
    }

    private sealed class CountingReviewSentimentService : IReviewSentimentService
    {
        private readonly IReadOnlyDictionary<string, ReviewAnalysis> _results;

        public CountingReviewSentimentService(IReadOnlyDictionary<string, ReviewAnalysis> results)
        {
            _results = results;
        }

        public int CallCount { get; private set; }

        public ReviewAnalysis Analyze(string reviewText)
        {
            CallCount++;

            if (_results.TryGetValue(reviewText, out var result))
                return result;

            throw new InvalidOperationException($"Нет тестового sentiment result для текста: {reviewText}");
        }
    }

    private sealed class StubSummaryGenerationService : ISummaryGenerationService
    {
        private readonly Func<ProductAnalysisReport, string, SummaryGenerationResult> _factory;

        public StubSummaryGenerationService(Func<ProductAnalysisReport, string, SummaryGenerationResult> factory)
        {
            _factory = factory;
        }

        public Task<SummaryGenerationResult> GenerateAsync(ProductAnalysisReport report, string fallbackSummary)
        {
            return Task.FromResult(_factory(report, fallbackSummary));
        }
    }

    private sealed class CountingSummaryGenerationService : ISummaryGenerationService
    {
        private readonly Func<ProductAnalysisReport, string, SummaryGenerationResult> _factory;

        public CountingSummaryGenerationService(Func<ProductAnalysisReport, string, SummaryGenerationResult> factory)
        {
            _factory = factory;
        }

        public int CallCount { get; private set; }

        public Task<SummaryGenerationResult> GenerateAsync(ProductAnalysisReport report, string fallbackSummary)
        {
            CallCount++;
            return Task.FromResult(_factory(report, fallbackSummary));
        }
    }

    private sealed class ProblemDetailsResponse
    {
        public string Title { get; set; } = string.Empty;
        public string Detail { get; set; } = string.Empty;
        public int? Status { get; set; }
    }

    private sealed class InMemoryProductAnalysisPersistence : IProductAnalysisPersistence
    {
        private readonly Dictionary<string, ProductAnalysisReport> _cache = new(StringComparer.Ordinal);
        private readonly List<(ProductAnalysisHistoryEntry Entry, ProductAnalysisReport Report)> _history = [];

        public Task<ProductAnalysisReport?> GetCachedReportAsync(
            string normalizedUrl,
            string cacheKeyVersion,
            DateTime minUpdatedAtUtc)
        {
            _cache.TryGetValue($"{cacheKeyVersion}::{normalizedUrl}", out var report);
            return Task.FromResult(report);
        }

        public Task SaveCachedReportAsync(string normalizedUrl, string cacheKeyVersion, ProductAnalysisReport report)
        {
            _cache[$"{cacheKeyVersion}::{normalizedUrl}"] = Clone(report);
            return Task.CompletedTask;
        }

        public Task AddHistoryEntryAsync(Guid userId, string normalizedUrl, ProductAnalysisReport report)
        {
            var entry = new ProductAnalysisHistoryEntry
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                NormalizedUrl = normalizedUrl,
                ProductName = report.ProductName,
                ProductUrl = report.Url,
                Summary = report.Summary,
                SummarySource = report.SummarySource,
                SentimentScore = report.SentimentScore,
                TotalReviews = report.TotalReviews,
                ProcessedReviewsCount = report.ProcessedReviewsCount,
                PositiveCount = report.PositiveCount,
                NegativeCount = report.NegativeCount,
                UncertainCount = report.UncertainCount,
                AvailableStoresCount = report.AvailableStoresCount,
                CreatedAtUtc = DateTime.UtcNow
            };

            _history.Add((entry, Clone(report)));

            return Task.CompletedTask;
        }

        public Task<ProductAnalysisReport?> GetLatestHistoryReportByNormalizedUrlAsync(
            Guid userId,
            string normalizedUrl)
        {
            var match = _history
                .LastOrDefault(item =>
                    item.Entry.UserId == userId
                    && string.Equals(item.Entry.NormalizedUrl, normalizedUrl, StringComparison.Ordinal));

            return Task.FromResult(match.Entry is null ? null : Clone(match.Report));
        }

        public Task<ProductAnalysisHistoryPage> GetHistoryAsync(
            Guid userId,
            string? productNameQuery,
            string sortBy,
            bool descending,
            int skip,
            int take)
        {
            var filtered = _history
                .Select(item => item.Entry)
                .Where(item => item.UserId == userId)
                .ToList();

            if (!string.IsNullOrWhiteSpace(productNameQuery))
            {
                filtered = filtered
                    .Where(item => item.ProductName.Contains(productNameQuery, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            filtered = ApplyOrdering(filtered, sortBy, descending);

            return Task.FromResult(new ProductAnalysisHistoryPage
            {
                ProductNameQuery = productNameQuery ?? string.Empty,
                SortBy = sortBy,
                Descending = descending,
                Skip = skip,
                Take = take,
                TotalCount = filtered.Count,
                Items = filtered.Skip(skip).Take(take).ToList()
            });
        }

        public Task<ProductAnalysisReport?> GetHistoryReportAsync(Guid userId, Guid historyEntryId)
        {
            var match = _history.FirstOrDefault(item => item.Entry.UserId == userId && item.Entry.Id == historyEntryId);
            return Task.FromResult(match.Entry is null ? null : Clone(match.Report));
        }

        public Task<bool> DeleteHistoryEntryAsync(Guid userId, Guid historyEntryId)
        {
            var removed = _history.RemoveAll(item => item.Entry.UserId == userId && item.Entry.Id == historyEntryId);
            return Task.FromResult(removed > 0);
        }

        public Task<int> ClearHistoryAsync(Guid userId)
        {
            var removed = _history.RemoveAll(item => item.Entry.UserId == userId);
            return Task.FromResult(removed);
        }

        public Task<int> ClearHistoryAsync(Guid userId, string? productNameQuery)
        {
            if (string.IsNullOrWhiteSpace(productNameQuery))
                return ClearHistoryAsync(userId);

            var removed = _history.RemoveAll(item =>
                item.Entry.UserId == userId
                && item.Entry.ProductName.Contains(productNameQuery, StringComparison.OrdinalIgnoreCase));

            return Task.FromResult(removed);
        }

        public async Task<ProductAnalysisReport> ReanalyzeFromHistoryAsync(Guid userId, Guid historyEntryId)
        {
            var report = await GetHistoryReportAsync(userId, historyEntryId);
            if (report is null)
                throw new KeyNotFoundException("Сохраненный анализ не найден.");

            return Clone(report);
        }

        private static List<ProductAnalysisHistoryEntry> ApplyOrdering(
            List<ProductAnalysisHistoryEntry> items,
            string sortBy,
            bool descending)
        {
            return (sortBy, descending) switch
            {
                ("sentimentScore", true) => items.OrderByDescending(item => item.SentimentScore).ToList(),
                ("sentimentScore", false) => items.OrderBy(item => item.SentimentScore).ToList(),
                ("productName", true) => items.OrderByDescending(item => item.ProductName).ToList(),
                ("productName", false) => items.OrderBy(item => item.ProductName).ToList(),
                ("createdAtUtc", true) => items.OrderByDescending(item => item.CreatedAtUtc).ToList(),
                _ => items.OrderBy(item => item.CreatedAtUtc).ToList()
            };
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
                AspectSummary = report.AspectSummary
            };
        }
    }

    private static string CreateAccessToken(Guid? userId = null)
    {
        var now = DateTime.UtcNow;
        var resolvedUserId = (userId ?? Guid.NewGuid()).ToString();
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("test-signing-key-1234567890-abcdef1234567890"));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, resolvedUserId),
            new Claim(ClaimTypes.NameIdentifier, resolvedUserId),
            new Claim(ClaimTypes.Email, "pipeline-test@example.com")
        };

        var token = new JwtSecurityToken(
            issuer: "ReviewInsight.Development",
            audience: "ReviewInsight.Client",
            claims: claims,
            notBefore: now.AddSeconds(-5),
            expires: now.AddMinutes(30),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
