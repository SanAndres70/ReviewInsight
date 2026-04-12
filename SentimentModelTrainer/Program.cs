using System.Text;
using System.Text.Json;
using Microsoft.ML;
using SentimentModelTrainer.Models;

Console.OutputEncoding = Encoding.UTF8;

var trainingDataPath = Path.GetFullPath(
    Path.Combine(
        AppContext.BaseDirectory,
        "..", "..", "..", "..",
        "SentimentApi", "Data", "training-data.json"));

var modelPath = Path.GetFullPath(
    Path.Combine(
        AppContext.BaseDirectory,
        "..", "..", "..", "..",
        "SentimentApi", "Data", "model.zip"));

if (!File.Exists(trainingDataPath))
{
    throw new FileNotFoundException("Не найден training-data.json.", trainingDataPath);
}

var json = await File.ReadAllTextAsync(trainingDataPath);

var trainingData = JsonSerializer.Deserialize<List<ReviewData>>(json, new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true
}) ?? throw new InvalidOperationException("Не удалось десериализовать training-data.json.");

if (trainingData.Count == 0)
{
    throw new InvalidOperationException("Обучающие данные пусты.");
}

var mlContext = new MLContext(seed: 1);

var fullData = mlContext.Data.LoadFromEnumerable(trainingData);
var split = mlContext.Data.TrainTestSplit(fullData, testFraction: 0.2);

var pipeline = mlContext.Transforms.Text.FeaturizeText(
        outputColumnName: "Features",
        inputColumnName: nameof(ReviewData.Text))
    .Append(mlContext.BinaryClassification.Trainers.SdcaLogisticRegression(
        labelColumnName: nameof(ReviewData.Sentiment),
        featureColumnName: "Features"));

var evaluationModel = pipeline.Fit(split.TrainSet);

var predictions = evaluationModel.Transform(split.TestSet);
var metrics = mlContext.BinaryClassification.Evaluate(
    predictions,
    labelColumnName: nameof(ReviewData.Sentiment));

var finalModel = pipeline.Fit(fullData);

Directory.CreateDirectory(Path.GetDirectoryName(modelPath)!);

using (var fileStream = File.Create(modelPath))
{
    mlContext.Model.Save(finalModel, fullData.Schema, fileStream);
}

Console.WriteLine("Модель обучена и сохранена.");
Console.WriteLine($"Путь к модели: {modelPath}");
Console.WriteLine();
Console.WriteLine("Метрики на test split:");
Console.WriteLine($"Accuracy:          {metrics.Accuracy:P2}");
Console.WriteLine($"F1Score:           {metrics.F1Score:P2}");
Console.WriteLine($"PositivePrecision: {metrics.PositivePrecision:P2}");
Console.WriteLine($"PositiveRecall:    {metrics.PositiveRecall:P2}");
Console.WriteLine($"AUC:               {metrics.AreaUnderRocCurve:P2}");