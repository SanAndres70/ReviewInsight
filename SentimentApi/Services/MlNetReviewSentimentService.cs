using System.Text.Json;
using Microsoft.ML;
using SentimentApi.Models.Domain;
using SentimentApi.Models.ML;
using SentimentApi.Services.Interfaces;

namespace SentimentApi.Services;

public class MlNetReviewSentimentService : IReviewSentimentService
{
    private readonly PredictionEngine<ReviewData, SentimentPrediction> _predictionEngine;
    public int TrainingItemsCount { get; }

    public MlNetReviewSentimentService()
    {
        var trainingFilePath = Path.Combine(AppContext.BaseDirectory, "Data", "training-data.json");

        if (!File.Exists(trainingFilePath))
            throw new FileNotFoundException("Файл training-data.json не найден.", trainingFilePath);

        var json = File.ReadAllText(trainingFilePath);

        var trainingData = JsonSerializer.Deserialize<List<ReviewData>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (trainingData is null || trainingData.Count == 0)
            throw new InvalidOperationException("Обучающие данные пусты.");

        TrainingItemsCount = trainingData.Count;

        var mlContext = new MLContext(seed: 1);
        var dataView = mlContext.Data.LoadFromEnumerable(trainingData);

        var pipeline = mlContext.Transforms.Text.FeaturizeText(
                outputColumnName: "Features",
                inputColumnName: nameof(ReviewData.Text))
            .Append(mlContext.BinaryClassification.Trainers.SdcaLogisticRegression(
                labelColumnName: nameof(ReviewData.Sentiment),
                featureColumnName: "Features"));

        var model = pipeline.Fit(dataView);

        _predictionEngine = mlContext.Model.CreatePredictionEngine<ReviewData, SentimentPrediction>(model);
    }

    public ReviewAnalysis Analyze(string reviewText)
    {
        if (string.IsNullOrWhiteSpace(reviewText))
            throw new ArgumentException("Текст отзыва пуст.");

        var prediction = _predictionEngine.Predict(new ReviewData { Text = reviewText });

        SentimentLabel label;

        if (prediction.Probability >= 0.8f)
            label = SentimentLabel.Positive;
        else if (prediction.Probability <= 0.2f)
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