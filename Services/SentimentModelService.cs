using System.Text.Json;
using Microsoft.ML;
using SentimentApi.Models;

namespace SentimentApi.Services;

public class SentimentModelService
{
    private readonly PredictionEngine<ReviewData, SentimentPrediction> _predictionEngine;
    public int TrainingItemsCount { get; }

    public SentimentModelService()
    {
        var trainingFilePath = Path.Combine(AppContext.BaseDirectory, "Data", "training-data.json");

        if (!File.Exists(trainingFilePath))
        {
            throw new FileNotFoundException("Файл обучающих данных не найден", trainingFilePath);
        }

        var json = File.ReadAllText(trainingFilePath);

        var trainingData = JsonSerializer.Deserialize<List<ReviewData>>(
            json,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

        if (trainingData is null || trainingData.Count == 0)
        {
            throw new InvalidOperationException("Обучающие данные пустые или не удалось прочитать JSON.");
        }

        TrainingItemsCount = trainingData.Count;

        var mlContext = new MLContext(seed: 1);

        var trainData = mlContext.Data.LoadFromEnumerable(trainingData);

        var pipeline = mlContext.Transforms.Text.FeaturizeText(
                outputColumnName: "Features",
                inputColumnName: nameof(ReviewData.Text))
            .Append(mlContext.BinaryClassification.Trainers.SdcaLogisticRegression(
                labelColumnName: nameof(ReviewData.Sentiment),
                featureColumnName: "Features"));

        var model = pipeline.Fit(trainData);

        _predictionEngine = mlContext.Model.CreatePredictionEngine<ReviewData, SentimentPrediction>(model);
    }

    public SentimentPrediction Predict(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("Текст отзыва не должен быть пустым.");
        }

        return _predictionEngine.Predict(new ReviewData { Text = text });
    }
}