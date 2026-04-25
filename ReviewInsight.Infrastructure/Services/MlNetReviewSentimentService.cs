using Microsoft.ML;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Models.ML;
using ReviewInsight.Application.Services.Interfaces;
using ReviewInsight.Infrastructure.Models.ML;

namespace ReviewInsight.Infrastructure.Services;

public class MlNetReviewSentimentService : IReviewSentimentService
{
    private readonly MLContext _mlContext;
    private readonly ITransformer _model;

    public MlNetReviewSentimentService()
    {
        var modelPath = Path.Combine(AppContext.BaseDirectory, "Data", "model.zip");

        if (!File.Exists(modelPath))
        {
            throw new FileNotFoundException(
                "Файл model.zip не найден. Сначала запустите SentimentModelTrainer.",
                modelPath);
        }

        _mlContext = new MLContext(seed: 1);

        using var stream = File.OpenRead(modelPath);
        _model = _mlContext.Model.Load(stream, out _);
    }

    public ReviewAnalysis Analyze(string reviewText)
    {
        if (string.IsNullOrWhiteSpace(reviewText))
        {
            throw new ArgumentException("Текст отзыва пуст.");
        }

        var predictionEngine =
            _mlContext.Model.CreatePredictionEngine<ReviewData, SentimentPrediction>(_model);

        var prediction = predictionEngine.Predict(new ReviewData
        {
            Text = reviewText
        });

        SentimentLabel label;

        if (prediction.Probability >= 0.7f)
            label = SentimentLabel.Positive;
        else if (prediction.Probability <= 0.3f)
            label = SentimentLabel.Negative;
        else
            label = SentimentLabel.Uncertain;

        return new ReviewAnalysis
        {
            Text = reviewText,
            Sentiment = label,
            Probability = prediction.Probability
        };
    }
}
