using SentimentApi.Models.Domain;
using SentimentApi.Models.ML;
using SentimentApi.Services.Interfaces;

namespace SentimentApi.Services;

public class ProductAnalysisService : IProductAnalysisService
{
    private readonly IReviewSourceService _reviewSourceService;
    private readonly IReviewSentimentService _reviewSentimentService;
    private readonly IAspectExtractionService _aspectExtractionService;
    private readonly ISummaryGenerationService _summaryGenerationService;

    public ProductAnalysisService(
        IReviewSourceService reviewSourceService,
        IReviewSentimentService reviewSentimentService,
        IAspectExtractionService aspectExtractionService,
        ISummaryGenerationService summaryGenerationService)
    {
        _reviewSourceService = reviewSourceService;
        _reviewSentimentService = reviewSentimentService;
        _aspectExtractionService = aspectExtractionService;
        _summaryGenerationService = summaryGenerationService;
    }

    public async Task<ProductAnalysisReport> AnalyzeByUrlAsync(ProductAnalysisRequest request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Url))
            throw new ArgumentException("URL товара не указан.");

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
            Url = productReviewSet.Url,
            TotalReviews = totalReviews,
            ProcessedReviewsCount = processedReviewsCount,
            PositiveCount = positiveCount,
            NegativeCount = negativeCount,
            UncertainCount = uncertainCount,
            SentimentScore = sentimentScore,
            AspectSummary = aspects,
            Summary = fallbackSummary,
            Reviews = analyzedReviews
        };

        var generatedSummary = await _summaryGenerationService.GenerateAsync(report, fallbackSummary);
        report.Summary = generatedSummary.Summary;
        report.SummarySource = generatedSummary.Source;

        return report;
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
}
