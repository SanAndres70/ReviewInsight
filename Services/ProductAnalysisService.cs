using SentimentApi.Mappers;
using SentimentApi.Models.Domain;
using SentimentApi.Models.DTO;
using SentimentApi.Models.ML;
using SentimentApi.Services.Interfaces;

namespace SentimentApi.Services;

public class ProductAnalysisService : IProductAnalysisService
{
    private readonly IReviewSourceService _reviewSourceService;
    private readonly IReviewSentimentService _reviewSentimentService;
    private readonly IAspectExtractionService _aspectExtractionService;

    public ProductAnalysisService(
        IReviewSourceService reviewSourceService,
        IReviewSentimentService reviewSentimentService,
        IAspectExtractionService aspectExtractionService)
    {
        _reviewSourceService = reviewSourceService;
        _reviewSentimentService = reviewSentimentService;
        _aspectExtractionService = aspectExtractionService;
    }

    public async Task<ProductAnalysisResult> AnalyzeByUrlAsync(string url)
    {
        var productReviewSet = await _reviewSourceService.GetReviewsByUrlAsync(url);

        var analyzedReviews = productReviewSet.Reviews
            .Select(r =>
            {
                var prediction = _reviewSentimentService.Analyze(r.Text);

                return ReviewMapper.ToDto(r, prediction.Sentiment);
            })
            .ToList();

        var positiveCount = analyzedReviews.Count(r => r.Sentiment == SentimentLabel.Positive);
        var negativeCount = analyzedReviews.Count(r => r.Sentiment == SentimentLabel.Negative);
        var uncertainCount = analyzedReviews.Count(r => r.Sentiment == SentimentLabel.Uncertain);

        var totalReviews = analyzedReviews.Count;

        var sentimentScore = totalReviews == 0
            ? 0
            : Math.Round((double)positiveCount / totalReviews * 100, 2);

        var aspects = _aspectExtractionService.Extract(analyzedReviews);

        return new ProductAnalysisResult
        {
            ProductName = productReviewSet.ProductName,
            Url = productReviewSet.Url,
            TotalReviews = totalReviews,
            PositiveCount = positiveCount,
            NegativeCount = negativeCount,
            UncertainCount = uncertainCount,
            SentimentScore = sentimentScore,
            Pros = aspects.Pros,
            Cons = aspects.Cons,
            Controversial = aspects.Controversial,
            Summary = BuildSummary(productReviewSet.ProductName, positiveCount, negativeCount, uncertainCount, aspects),
            Reviews = analyzedReviews
        };
    }

    private static string BuildSummary(
        string productName,
        int positiveCount,
        int negativeCount,
        int uncertainCount,
        ProductAspectSummary aspects)
    {
        var tone = positiveCount > negativeCount
            ? "в целом воспринимается положительно"
            : positiveCount < negativeCount
                ? "в целом воспринимается скорее отрицательно"
                : "получает смешанные оценки";

        var prosText = aspects.Pros.Count > 0
            ? $"К основным плюсам относят: {string.Join(", ", aspects.Pros)}."
            : "Явно выраженные плюсы пока не выделены.";

        var consText = aspects.Cons.Count > 0
            ? $"К основным минусам относят: {string.Join(", ", aspects.Cons)}."
            : "Явно выраженные минусы пока не выделены.";

        var controversialText = aspects.Controversial.Count > 0
            ? $"Спорные характеристики: {string.Join(", ", aspects.Controversial)}."
            : "Спорные характеристики не выявлены.";

        return $"{productName} {tone}. Положительных отзывов: {positiveCount}, отрицательных: {negativeCount}, неопределённых: {uncertainCount}. {prosText} {consText} {controversialText}";
    }
}