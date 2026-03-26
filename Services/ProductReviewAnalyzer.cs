using SentimentApi.Models;

namespace SentimentApi.Services;

public class ProductReviewAnalyzer
{
    private readonly SentimentModelService _sentimentModelService;

    public ProductReviewAnalyzer(SentimentModelService sentimentModelService)
    {
        _sentimentModelService = sentimentModelService;
    }

    public ProductAnalysisResult Analyze(ProductReviewsFile input)
    {
        var result = new ProductAnalysisResult
        {
            ProductName = input.ProductName
        };

        foreach (var review in input.Reviews)
        {
            var prediction = _sentimentModelService.Predict(review);

            result.Reviews.Add(new ReviewAnalysisItem
            {
                Text = review,
                IsPositive = prediction.Prediction,
                Probability = prediction.Probability
            });

            if (prediction.Prediction)
                result.PositiveCount++;
            else
                result.NegativeCount++;
        }

        result.TotalReviews = input.Reviews.Count;

        if (result.TotalReviews > 0)
        {
            result.SentimentScore = (float)result.PositiveCount / result.TotalReviews * 100f;
            result.AveragePositiveProbability = result.Reviews.Average(r => r.Probability);
        }

        return result;
    }
}