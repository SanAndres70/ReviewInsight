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

public sealed class ProductAnalysisEndpointTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task AnalyzeByUrl_Returns200AndNormalizedContract()
    {
        var report = new ProductAnalysisReport
        {
            ProductName = "Холодильник LG GC-B509SECL",
            Url = "https://www.mvideo.ru/products/holodilnik-lg-gc-b509secl-20000001/reviews",
            TotalReviews = 18,
            ProcessedReviewsCount = 10,
            PositiveCount = 7,
            NegativeCount = 2,
            UncertainCount = 1,
            SentimentScore = 70,
            Summary = "Итоговая сводка по отзывам.",
            SummarySource = "RuleBasedFallback",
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
            AspectSummary = new ProductAspectSummary
            {
                Pros = ["тихий", "вместительный"],
                Cons = ["маркий корпус"],
                Controversial = ["шум компрессора"],
                Insights =
                [
                    new ProductAspectInsight
                    {
                        Aspect = "шум",
                        PositiveMentions = 3,
                        NegativeMentions = 2,
                        PositiveShare = 60,
                        NegativeShare = 40,
                        DominantSentiment = "Positive",
                        PositiveExamples = ["Тихо работает"],
                        NegativeExamples = ["Иногда слышно компрессор"]
                    }
                ]
            },
            Reviews =
            [
                new ReviewAnalysis
                {
                    Text = "Плюсы Тихо работает",
                    Sentiment = SentimentLabel.Positive,
                    Probability = 0.97f
                }
            ]
        };

        await using var factory = new TestApplicationFactory(new StubProductAnalysisService(report));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken());

        var response = await client.PostAsJsonAsync(
            "/api/product/analyze-by-url",
            new AnalyzeProductByUrlRequest
            {
                Url = "https://www.mvideo.ru/products/holodilnik-lg-gc-b509secl-20000001",
                ForceRefresh = true
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ProductAnalysisResult>(JsonOptions);

        Assert.NotNull(payload);
        Assert.Equal(report.ProductName, payload.ProductName);
        Assert.Equal(report.TotalReviews, payload.TotalReviews);
        Assert.Equal(report.ProcessedReviewsCount, payload.ProcessedReviewsCount);
        Assert.Equal(report.SummarySource, payload.SummarySource);
        Assert.Equal(report.CacheStatus, payload.CacheStatus);
        Assert.Equal(2, payload.AvailableStoresCount);
        Assert.Single(payload.Stores);
        Assert.Equal("S018", payload.Stores[0].StoreId);
        Assert.Equal(["тихий", "вместительный"], payload.Pros);
        Assert.Single(payload.Reviews);
    }

    [Fact]
    public async Task AnalyzeByUrl_Returns400_WhenUrlIsEmpty()
    {
        await using var factory = new TestApplicationFactory(new StubProductAnalysisService());
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken());

        var response = await client.PostAsJsonAsync(
            "/api/product/analyze-by-url",
            new AnalyzeProductByUrlRequest
            {
                Url = string.Empty
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ProblemDetailsResponse>(JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal("Некорректный запрос", payload.Title);
    }

    [Fact]
    public async Task AnalyzeByUrl_Returns400_WhenUrlIsInvalid()
    {
        await using var factory = new TestApplicationFactory(new StubProductAnalysisService());
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken());

        var response = await client.PostAsJsonAsync(
            "/api/product/analyze-by-url",
            new AnalyzeProductByUrlRequest
            {
                Url = "not-a-url"
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ProblemDetailsResponse>(JsonOptions);
        Assert.NotNull(payload);
        Assert.Contains("абсолютную ссылку", payload.Detail);
    }

    [Theory]
    [InlineData(typeof(KeyNotFoundException), HttpStatusCode.NotFound, "Данные не найдены")]
    [InlineData(typeof(HttpRequestException), HttpStatusCode.BadGateway, "Ошибка внешнего источника отзывов")]
    [InlineData(typeof(TaskCanceledException), HttpStatusCode.GatewayTimeout, "Внешний источник отзывов не ответил вовремя")]
    public async Task AnalyzeByUrl_MapsKnownExceptions(
        Type exceptionType,
        HttpStatusCode expectedStatusCode,
        string expectedTitle)
    {
        var exception = (Exception)Activator.CreateInstance(exceptionType, "Тестовая ошибка")!;

        await using var factory = new TestApplicationFactory(new StubProductAnalysisService(exception));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken());

        var response = await client.PostAsJsonAsync(
            "/api/product/analyze-by-url",
            new AnalyzeProductByUrlRequest
            {
                Url = "https://www.mvideo.ru/products/test-100/reviews"
            });

        Assert.Equal(expectedStatusCode, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ProblemDetailsResponse>(JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal(expectedTitle, payload.Title);
        Assert.Equal("Тестовая ошибка", payload.Detail);
    }

    [Fact]
    public async Task AnalyzeByUrl_Returns401_WhenBearerTokenIsMissing()
    {
        await using var factory = new TestApplicationFactory(new StubProductAnalysisService());
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/product/analyze-by-url",
            new AnalyzeProductByUrlRequest
            {
                Url = "https://www.mvideo.ru/products/test-100/reviews"
            });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetHistory_ReturnsMappedHistoryItems()
    {
        var userId = Guid.NewGuid();

        await using var factory = new TestApplicationFactory(new StubProductAnalysisService(
            history:
            [
                new ProductAnalysisHistoryEntry
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    NormalizedUrl = "https://www.mvideo.ru/products/test-100",
                    ProductName = "Тестовый товар",
                    ProductUrl = "https://www.mvideo.ru/products/test-100/reviews",
                    Summary = "Итог по товару.",
                    SummarySource = "RuleBasedFallback",
                    SentimentScore = 75,
                    TotalReviews = 8,
                    ProcessedReviewsCount = 6,
                    PositiveCount = 4,
                    NegativeCount = 1,
                    UncertainCount = 1,
                    AvailableStoresCount = 2,
                    CreatedAtUtc = new DateTime(2026, 4, 25, 12, 0, 0, DateTimeKind.Utc)
                }
            ]));

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        var response = await client.GetAsync("/api/product/history?take=5");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ProductAnalysisHistoryPageDto>(JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal(string.Empty, payload.ProductNameQuery);
        Assert.Equal(0, payload.Skip);
        Assert.Equal(5, payload.Take);
        Assert.Equal(1, payload.TotalCount);
        Assert.Single(payload.Items);
        Assert.Equal("Тестовый товар", payload.Items[0].ProductName);
        Assert.Equal("RuleBasedFallback", payload.Items[0].SummarySource);
    }

    [Fact]
    public async Task GetHistory_AppliesProductNameFilter()
    {
        var userId = Guid.NewGuid();

        await using var factory = new TestApplicationFactory(new StubProductAnalysisService(
            history:
            [
                new ProductAnalysisHistoryEntry
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    NormalizedUrl = "https://www.mvideo.ru/products/phone-100",
                    ProductName = "Смартфон Test X",
                    ProductUrl = "https://www.mvideo.ru/products/phone-100/reviews",
                    Summary = "Итог по смартфону.",
                    SummarySource = "RuleBasedFallback",
                    CreatedAtUtc = DateTime.UtcNow
                },
                new ProductAnalysisHistoryEntry
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    NormalizedUrl = "https://www.mvideo.ru/products/fridge-100",
                    ProductName = "Холодильник Test Y",
                    ProductUrl = "https://www.mvideo.ru/products/fridge-100/reviews",
                    Summary = "Итог по холодильнику.",
                    SummarySource = "RuleBasedFallback",
                    CreatedAtUtc = DateTime.UtcNow.AddMinutes(-1)
                }
            ]));

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        var response = await client.GetAsync("/api/product/history?productName=%D1%81%D0%BC%D0%B0%D1%80%D1%82&take=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ProductAnalysisHistoryPageDto>(JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal("смарт", payload.ProductNameQuery);
        Assert.Equal(1, payload.TotalCount);
        Assert.Single(payload.Items);
        Assert.Equal("Смартфон Test X", payload.Items[0].ProductName);
    }

    [Fact]
    public async Task GetHistory_AppliesSortingBySentimentScore()
    {
        var userId = Guid.NewGuid();

        await using var factory = new TestApplicationFactory(new StubProductAnalysisService(
            history:
            [
                new ProductAnalysisHistoryEntry
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    ProductName = "Товар A",
                    ProductUrl = "https://www.mvideo.ru/products/a/reviews",
                    Summary = "A",
                    SummarySource = "RuleBasedFallback",
                    SentimentScore = 20,
                    CreatedAtUtc = DateTime.UtcNow
                },
                new ProductAnalysisHistoryEntry
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    ProductName = "Товар B",
                    ProductUrl = "https://www.mvideo.ru/products/b/reviews",
                    Summary = "B",
                    SummarySource = "RuleBasedFallback",
                    SentimentScore = 80,
                    CreatedAtUtc = DateTime.UtcNow.AddMinutes(-1)
                }
            ]));

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        var response = await client.GetAsync("/api/product/history?sortBy=sentimentScore&descending=true");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ProductAnalysisHistoryPageDto>(JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal("sentimentScore", payload.SortBy);
        Assert.True(payload.Descending);
        Assert.Equal("Товар B", payload.Items[0].ProductName);
    }

    [Fact]
    public async Task GetHistoryReport_ReturnsFullSavedReport()
    {
        var userId = Guid.NewGuid();
        var historyEntryId = Guid.NewGuid();
        var report = new ProductAnalysisReport
        {
            ProductName = "Тестовый товар",
            Url = "https://www.mvideo.ru/products/test-100/reviews",
            TotalReviews = 8,
            ProcessedReviewsCount = 6,
            PositiveCount = 4,
            NegativeCount = 1,
            UncertainCount = 1,
            SentimentScore = 75,
            Summary = "Итог по товару.",
            SummarySource = "RuleBasedFallback",
            CacheStatus = "Miss",
            AspectSummary = new ProductAspectSummary
            {
                Pros = ["экран"],
                Cons = ["батарея"],
                Controversial = [],
                Insights = []
            },
            Stores = [],
            Reviews = []
        };

        await using var factory = new TestApplicationFactory(new StubProductAnalysisService(
            report: report,
            history:
            [
                new ProductAnalysisHistoryEntry
                {
                    Id = historyEntryId,
                    UserId = userId,
                    NormalizedUrl = "https://www.mvideo.ru/products/test-100",
                    ProductName = "Тестовый товар",
                    ProductUrl = "https://www.mvideo.ru/products/test-100/reviews",
                    Summary = "Итог по товару.",
                    SummarySource = "RuleBasedFallback",
                    SentimentScore = 75,
                    TotalReviews = 8,
                    ProcessedReviewsCount = 6,
                    PositiveCount = 4,
                    NegativeCount = 1,
                    UncertainCount = 1,
                    AvailableStoresCount = 0,
                    CreatedAtUtc = new DateTime(2026, 4, 25, 12, 0, 0, DateTimeKind.Utc)
                }
            ],
            historyReport: report));

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        var response = await client.GetAsync($"/api/product/history/{historyEntryId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<ProductAnalysisResult>(JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal("Тестовый товар", payload.ProductName);
        Assert.Equal("History", payload.CacheStatus);
    }

    [Fact]
    public async Task DeleteHistoryEntry_Returns204()
    {
        var userId = Guid.NewGuid();
        var historyEntryId = Guid.NewGuid();

        await using var factory = new TestApplicationFactory(new StubProductAnalysisService(
            history:
            [
                new ProductAnalysisHistoryEntry
                {
                    Id = historyEntryId,
                    UserId = userId,
                    NormalizedUrl = "https://www.mvideo.ru/products/test-100",
                    ProductName = "Тестовый товар",
                    ProductUrl = "https://www.mvideo.ru/products/test-100/reviews",
                    Summary = "Итог по товару.",
                    SummarySource = "RuleBasedFallback",
                    CreatedAtUtc = DateTime.UtcNow
                }
            ]));

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        var response = await client.DeleteAsync($"/api/product/history/{historyEntryId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task ClearHistory_Returns204()
    {
        var userId = Guid.NewGuid();

        await using var factory = new TestApplicationFactory(new StubProductAnalysisService(
            history:
            [
                new ProductAnalysisHistoryEntry
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    NormalizedUrl = "https://www.mvideo.ru/products/test-100",
                    ProductName = "Тестовый товар",
                    ProductUrl = "https://www.mvideo.ru/products/test-100/reviews",
                    Summary = "Итог по товару.",
                    SummarySource = "RuleBasedFallback",
                    CreatedAtUtc = DateTime.UtcNow
                }
            ]));

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        var response = await client.DeleteAsync("/api/product/history");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task ClearHistory_WithProductNameFilter_Returns204()
    {
        var userId = Guid.NewGuid();

        await using var factory = new TestApplicationFactory(new StubProductAnalysisService(
            history:
            [
                new ProductAnalysisHistoryEntry
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    ProductName = "Смартфон Test X",
                    ProductUrl = "https://www.mvideo.ru/products/x/reviews",
                    Summary = "X",
                    SummarySource = "RuleBasedFallback",
                    CreatedAtUtc = DateTime.UtcNow
                }
            ]));

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        var response = await client.DeleteAsync("/api/product/history?productName=%D1%81%D0%BC%D0%B0%D1%80%D1%82");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task ReanalyzeHistoryEntry_ReturnsUpdatedReport()
    {
        var userId = Guid.NewGuid();
        var historyEntryId = Guid.NewGuid();

        await using var factory = new TestApplicationFactory(new StubProductAnalysisService(
            report: new ProductAnalysisReport
            {
                ProductName = "Переанализированный товар",
                Url = "https://www.mvideo.ru/products/test-200/reviews",
                Summary = "Новый анализ.",
                SummarySource = "RuleBasedFallback",
                CacheStatus = "Bypass",
                AspectSummary = new ProductAspectSummary(),
                Stores = [],
                Reviews = []
            },
            history:
            [
                new ProductAnalysisHistoryEntry
                {
                    Id = historyEntryId,
                    UserId = userId,
                    ProductName = "Старый товар",
                    ProductUrl = "https://www.mvideo.ru/products/test-200/reviews",
                    Summary = "Старый анализ.",
                    SummarySource = "RuleBasedFallback",
                    CreatedAtUtc = DateTime.UtcNow
                }
            ]));

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        var response = await client.PostAsync($"/api/product/history/{historyEntryId}/reanalyze", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<ProductAnalysisResult>(JsonOptions);
        Assert.NotNull(payload);
        Assert.Equal("Переанализированный товар", payload.ProductName);
        Assert.Equal("Bypass", payload.CacheStatus);
    }

    private sealed class TestApplicationFactory : WebApplicationFactory<Program>
    {
        private readonly IProductAnalysisService _productAnalysisService;

        public TestApplicationFactory(IProductAnalysisService productAnalysisService)
        {
            _productAnalysisService = productAnalysisService;
        }

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            builder.UseSetting("DisableLocalConfiguration", "true");
            builder.UseSetting("Jwt:SigningKey", "test-signing-key-1234567890-abcdef1234567890");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IProductAnalysisService>();
                services.AddScoped(_ => _productAnalysisService);
            });
        }
    }

    private sealed class StubProductAnalysisService : IProductAnalysisService
    {
        private readonly ProductAnalysisReport? _report;
        private readonly Exception? _exception;
        private readonly List<ProductAnalysisHistoryEntry> _history = [];
        private readonly ProductAnalysisReport? _historyReport;

        public StubProductAnalysisService(
            ProductAnalysisReport? report = null,
            IReadOnlyList<ProductAnalysisHistoryEntry>? history = null,
            ProductAnalysisReport? historyReport = null)
        {
            _report = report;
            _history = history?.ToList() ?? [];
            _historyReport = historyReport;
        }

        public StubProductAnalysisService(Exception exception)
        {
            _exception = exception;
        }

        public Task<ProductAnalysisReport> AnalyzeByUrlAsync(ProductAnalysisRequest request)
        {
            if (_exception is not null)
                throw _exception;

            if (_report is null)
                throw new InvalidOperationException("Тестовый отчет не задан.");

            return Task.FromResult(_report);
        }

        public Task<ProductAnalysisHistoryPage> GetHistoryAsync(
            Guid userId,
            string? productNameQuery,
            string? sortBy,
            bool descending,
            int skip,
            int take)
        {
            var filtered = _history
                .Where(item => item.UserId == userId);

            if (!string.IsNullOrWhiteSpace(productNameQuery))
            {
                filtered = filtered.Where(item =>
                    item.ProductName.Contains(productNameQuery, StringComparison.OrdinalIgnoreCase));
            }

            var filteredItems = filtered.ToList();
            filteredItems = ApplyOrdering(filteredItems, sortBy, descending);

            var items = filteredItems
                .Skip(skip)
                .Take(take)
                .ToList();

            return Task.FromResult(new ProductAnalysisHistoryPage
            {
                ProductNameQuery = productNameQuery ?? string.Empty,
                SortBy = NormalizeSortBy(sortBy),
                Descending = descending,
                Skip = skip,
                Take = take,
                TotalCount = filteredItems.Count,
                Items = items
            });
        }

        public Task<ProductAnalysisReport> GetHistoryReportAsync(Guid userId, Guid historyEntryId)
        {
            if (_historyReport is null)
                throw new KeyNotFoundException("Сохраненный анализ не найден.");

            return Task.FromResult(new ProductAnalysisReport
            {
                ProductName = _historyReport.ProductName,
                Url = _historyReport.Url,
                TotalReviews = _historyReport.TotalReviews,
                ProcessedReviewsCount = _historyReport.ProcessedReviewsCount,
                PositiveCount = _historyReport.PositiveCount,
                NegativeCount = _historyReport.NegativeCount,
                UncertainCount = _historyReport.UncertainCount,
                SentimentScore = _historyReport.SentimentScore,
                Summary = _historyReport.Summary,
                SummarySource = _historyReport.SummarySource,
                CacheStatus = "History",
                AvailableStoresCount = _historyReport.AvailableStoresCount,
                Stores = _historyReport.Stores,
                Reviews = _historyReport.Reviews,
                AspectSummary = _historyReport.AspectSummary
            });
        }

        public Task DeleteHistoryEntryAsync(Guid userId, Guid historyEntryId)
        {
            var removed = _history.RemoveAll(item => item.UserId == userId && item.Id == historyEntryId);
            if (removed == 0)
                throw new KeyNotFoundException("Сохраненный анализ не найден.");

            return Task.CompletedTask;
        }

        public Task ClearHistoryAsync(Guid userId)
        {
            _history.RemoveAll(item => item.UserId == userId);
            return Task.CompletedTask;
        }

        public Task ClearHistoryAsync(Guid userId, string? productNameQuery)
        {
            if (string.IsNullOrWhiteSpace(productNameQuery))
            {
                _history.RemoveAll(item => item.UserId == userId);
                return Task.CompletedTask;
            }

            _history.RemoveAll(item =>
                item.UserId == userId
                && item.ProductName.Contains(productNameQuery, StringComparison.OrdinalIgnoreCase));

            return Task.CompletedTask;
        }

        public Task<ProductAnalysisReport> ReanalyzeFromHistoryAsync(Guid userId, Guid historyEntryId)
        {
            if (_report is null)
                throw new KeyNotFoundException("Сохраненный анализ не найден.");

            return Task.FromResult(_report);
        }

        private static List<ProductAnalysisHistoryEntry> ApplyOrdering(
            List<ProductAnalysisHistoryEntry> items,
            string? sortBy,
            bool descending)
        {
            return NormalizeSortBy(sortBy) switch
            {
                "sentimentScore" when descending => items.OrderByDescending(item => item.SentimentScore).ToList(),
                "sentimentScore" => items.OrderBy(item => item.SentimentScore).ToList(),
                "productName" when descending => items.OrderByDescending(item => item.ProductName).ToList(),
                "productName" => items.OrderBy(item => item.ProductName).ToList(),
                "createdAtUtc" when descending => items.OrderByDescending(item => item.CreatedAtUtc).ToList(),
                _ => items.OrderBy(item => item.CreatedAtUtc).ToList()
            };
        }

        private static string NormalizeSortBy(string? sortBy)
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
    }

    private sealed class ProblemDetailsResponse
    {
        public string Title { get; set; } = string.Empty;
        public string Detail { get; set; } = string.Empty;
        public int? Status { get; set; }
    }

    private static string CreateAccessToken(Guid? userId = null)
    {
        var now = DateTime.UtcNow;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("test-signing-key-1234567890-abcdef1234567890"));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var resolvedUserId = userId ?? Guid.NewGuid();
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, resolvedUserId.ToString()),
            new Claim(ClaimTypes.NameIdentifier, resolvedUserId.ToString()),
            new Claim(ClaimTypes.Email, "test@example.com")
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
