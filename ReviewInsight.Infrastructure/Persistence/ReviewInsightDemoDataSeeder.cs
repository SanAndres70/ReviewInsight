using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Models.ML;
using ReviewInsight.Infrastructure.Persistence.Entities;

namespace ReviewInsight.Infrastructure.Persistence;

public static class ReviewInsightDemoDataSeeder
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly Guid DemoUserId = Guid.Parse("2e5d9a2b-0979-4d88-9824-7317dcf14c11");
    private static readonly Guid AdminUserId = Guid.Parse("d87b7c44-9316-49c8-b7a9-f4f3f9d4b5d0");
    private static readonly Guid AnalysisId = Guid.Parse("3abecfb2-772d-46fb-a3f0-e13848a055f5");
    private static readonly Guid CacheId = Guid.Parse("b7112f48-c492-4525-8571-c45c7d808c13");

    public static async Task SeedAsync(ReviewInsightDbContext dbContext)
    {
        var now = DateTime.UtcNow;

        await EnsureUserAsync(
            dbContext,
            DemoUserId,
            "demo@reviewinsight.local",
            "Demo User",
            "Demo12345",
            now.AddDays(-2));

        await EnsureUserAsync(
            dbContext,
            AdminUserId,
            "admin@reviewinsight.local",
            "Admin User",
            "Admin12345",
            now.AddDays(-2));

        if (await dbContext.ProductAnalysisHistory.AnyAsync(history => history.Id == AnalysisId))
            return;

        var report = BuildDemoReport();
        var reportJson = JsonSerializer.Serialize(CloneReport(report, "History"), JsonOptions);
        var createdAtUtc = now.AddHours(-3);

        var history = new ProductAnalysisHistoryEntity
        {
            Id = AnalysisId,
            UserId = DemoUserId,
            NormalizedUrl = report.Url,
            ProductName = report.ProductName,
            ProductUrl = report.Url,
            Source = "M.Video",
            ReportJson = reportJson,
            Summary = report.Summary,
            SummarySource = report.SummarySource,
            SentimentScore = report.SentimentScore,
            TotalReviews = report.TotalReviews,
            ProcessedReviewsCount = report.ProcessedReviewsCount,
            PositiveCount = report.PositiveCount,
            NegativeCount = report.NegativeCount,
            UncertainCount = report.UncertainCount,
            AvailableStoresCount = report.AvailableStoresCount,
            CreatedAtUtc = createdAtUtc,
            ProcessedReviews =
            [
                BuildReview(1, "Отличный экран и быстро работает, за свои деньги хороший вариант.", "Positive", 0.91, createdAtUtc),
                BuildReview(2, "Батарея держит средне, к вечеру приходится заряжать.", "Negative", 0.78, createdAtUtc),
                BuildReview(3, "Камера нормальная при дневном свете, ночью качество спорное.", "Uncertain", 0.61, createdAtUtc),
                BuildReview(4, "Доставка была быстрой, товар пришел без повреждений.", "Positive", 0.87, createdAtUtc)
            ],
            AnalysisAspects =
            [
                BuildAspect("экран", "Pro", 3, 3, 0),
                BuildAspect("производительность", "Pro", 2, 2, 0),
                BuildAspect("батарея", "Con", 2, 0, 2),
                BuildAspect("камера", "Controversial", 2, 1, 1)
            ]
        };

        dbContext.ProductAnalysisHistory.Add(history);

        if (!await dbContext.CachedProductAnalyses.AnyAsync(cache =>
                cache.NormalizedUrl == report.Url && cache.CacheKeyVersion == "v1"))
        {
            dbContext.CachedProductAnalyses.Add(new CachedProductAnalysisEntity
            {
                Id = CacheId,
                NormalizedUrl = report.Url,
                CacheKeyVersion = "v1",
                ProductName = report.ProductName,
                ProductUrl = report.Url,
                Source = "M.Video",
                ReportJson = JsonSerializer.Serialize(CloneReport(report, "Miss"), JsonOptions),
                UpdatedAtUtc = now,
                ExpiresAtUtc = now.AddMinutes(30)
            });
        }

        await dbContext.SaveChangesAsync();
    }

    private static async Task EnsureUserAsync(
        ReviewInsightDbContext dbContext,
        Guid userId,
        string email,
        string displayName,
        string password,
        DateTime createdAtUtc)
    {
        if (await dbContext.Users.AnyAsync(user => user.Email == email))
            return;

        var user = new UserAccount
        {
            Id = userId,
            Email = email,
            DisplayName = displayName,
            CreatedAtUtc = createdAtUtc
        };

        var passwordHasher = new PasswordHasher<UserAccount>();
        user.PasswordHash = passwordHasher.HashPassword(user, password);

        dbContext.Users.Add(new UserEntity
        {
            Id = user.Id,
            Email = user.Email,
            DisplayName = user.DisplayName,
            PasswordHash = user.PasswordHash,
            CreatedAtUtc = user.CreatedAtUtc
        });

        await dbContext.SaveChangesAsync();
    }

    private static ProcessedReviewEntity BuildReview(
        int sortOrder,
        string text,
        string sentiment,
        double sentimentScore,
        DateTime createdAtUtc)
    {
        return new ProcessedReviewEntity
        {
            Id = Guid.NewGuid(),
            AnalysisId = AnalysisId,
            SortOrder = sortOrder,
            Text = text,
            Sentiment = sentiment,
            SentimentScore = sentimentScore,
            CreatedAtUtc = createdAtUtc
        };
    }

    private static AnalysisAspectEntity BuildAspect(
        string aspectText,
        string aspectType,
        int mentionCount,
        int positiveMentions,
        int negativeMentions)
    {
        return new AnalysisAspectEntity
        {
            Id = Guid.NewGuid(),
            AnalysisId = AnalysisId,
            AspectText = aspectText,
            AspectType = aspectType,
            MentionCount = mentionCount,
            PositiveMentions = positiveMentions,
            NegativeMentions = negativeMentions
        };
    }

    private static ProductAnalysisReport BuildDemoReport()
    {
        return new ProductAnalysisReport
        {
            ProductName = "Демо-смартфон M.Video ReviewInsight",
            Url = "https://www.mvideo.ru/products/demo-reviewinsight-123456",
            TotalReviews = 6,
            ProcessedReviewsCount = 4,
            PositiveCount = 2,
            NegativeCount = 1,
            UncertainCount = 1,
            SentimentScore = 50,
            Summary = "Демо-смартфон M.Video ReviewInsight получает смешанные оценки. Пользователи хвалят экран, скорость работы и доставку. Основные замечания связаны с автономностью: батарея у части покупателей разряжается к вечеру. Камера воспринимается спорно: днем качество устраивает, ночью результат слабее. В базе эта запись нужна для демонстрации связи пользователя, истории анализа, обработанных отзывов, аспектов и кэша.",
            SummarySource = "Seed",
            CacheStatus = "History",
            AvailableStoresCount = 2,
            Reviews =
            [
                new ReviewAnalysis { Text = "Отличный экран и быстро работает, за свои деньги хороший вариант.", Sentiment = SentimentLabel.Positive, Probability = 0.91f },
                new ReviewAnalysis { Text = "Батарея держит средне, к вечеру приходится заряжать.", Sentiment = SentimentLabel.Negative, Probability = 0.78f },
                new ReviewAnalysis { Text = "Камера нормальная при дневном свете, ночью качество спорное.", Sentiment = SentimentLabel.Uncertain, Probability = 0.61f },
                new ReviewAnalysis { Text = "Доставка была быстрой, товар пришел без повреждений.", Sentiment = SentimentLabel.Positive, Probability = 0.87f }
            ],
            AspectSummary = new ProductAspectSummary
            {
                Pros = ["экран", "производительность"],
                Cons = ["батарея"],
                Controversial = ["камера"],
                Insights =
                [
                    new ProductAspectInsight { Aspect = "экран", PositiveMentions = 3, NegativeMentions = 0, TotalMentions = 3, PositiveShare = 100, NegativeShare = 0, DominantSentiment = "Positive" },
                    new ProductAspectInsight { Aspect = "производительность", PositiveMentions = 2, NegativeMentions = 0, TotalMentions = 2, PositiveShare = 100, NegativeShare = 0, DominantSentiment = "Positive" },
                    new ProductAspectInsight { Aspect = "батарея", PositiveMentions = 0, NegativeMentions = 2, TotalMentions = 2, PositiveShare = 0, NegativeShare = 100, DominantSentiment = "Negative" },
                    new ProductAspectInsight { Aspect = "камера", PositiveMentions = 1, NegativeMentions = 1, TotalMentions = 2, PositiveShare = 50, NegativeShare = 50, DominantSentiment = "Mixed" }
                ]
            }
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
            Reviews = report.Reviews,
            AspectSummary = report.AspectSummary
        };
    }
}
