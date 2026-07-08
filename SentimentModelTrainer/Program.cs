using System.Text;
using System.Text.Json;
using Microsoft.ML;
using SentimentModelTrainer.Models;
using SentimentModelTrainer.Services;

Console.OutputEncoding = Encoding.UTF8;

var modeArg = args.Length > 0 ? args[0].ToLowerInvariant() : "train";

switch (modeArg)
{
    case "train":
        await TrainLegacyModelAsync();
        break;
    case "onnx":
        await PrepareOnnxModelAsync();
        break;
    default:
        Console.WriteLine($"Неизвестный режим: {modeArg}");
        Console.WriteLine("Использование: dotnet run --project SentimentModelTrainer -- [train|onnx]");
        break;
}

return;

static async Task TrainLegacyModelAsync()
{
    Console.WriteLine("=== Режим: Обучение ML.NET модели ===");

    var trainingDataPath = GetDataPath("training-data.json");
    var modelPath = GetDataPath("model.zip");

    if (!File.Exists(trainingDataPath))
        throw new FileNotFoundException("Не найден training-data.json.", trainingDataPath);

    var json = await File.ReadAllTextAsync(trainingDataPath);
    var trainingData = JsonSerializer.Deserialize<List<ReviewData>>(json, new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true
    }) ?? throw new InvalidOperationException("Не удалось десериализовать training-data.json.");

    if (trainingData.Count == 0)
        throw new InvalidOperationException("Обучающие данные пусты.");

    Console.WriteLine($"Загружено {trainingData.Count} записей для обучения.");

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
}

static async Task PrepareOnnxModelAsync()
{
    Console.WriteLine("=== Режим: Подготовка ONNX модели ===");

    const string modelId = "sismetanin/rubert-ru-sentiment-rureviews";
    const int maxSequenceLength = 128;

    var outputDir = GetOnnxOutputDir();
    var venvDir = GetPythonVenvDir();

    Directory.CreateDirectory(outputDir);
    Console.WriteLine($"Целевая директория: {outputDir}");

    var pythonEnvironment = new PythonEnvironmentService();
    var exporter = new OnnxModelExporter();
    var validator = new OnnxModelValidator();

    var pythonExecutable = await pythonEnvironment.EnsureReadyAsync(venvDir);
    await exporter.ExportAsync(pythonExecutable, modelId, outputDir, maxSequenceLength);
    validator.ValidateArtifacts(outputDir, maxSequenceLength);
    validator.SaveModelInfo(modelId, outputDir, maxSequenceLength);

    Console.WriteLine();
    Console.WriteLine("=== ONNX модель подготовлена ===");
    Console.WriteLine($"Директория: {outputDir}");
    Console.WriteLine();
    Console.WriteLine("Следующий шаг: добавьте OnnxReviewSentimentService в API.");
}

static string GetDataPath(string fileName)
{
    return Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory,
        "..", "..", "..", "..",
        "SentimentApi", "Data", fileName));
}

static string GetOnnxOutputDir()
{
    return Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory,
        "..", "..", "..", "..",
        "SentimentApi", "Data", "OnnxSentiment"));
}

static string GetPythonVenvDir()
{
    return Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory,
        "..", "..", "..",
        ".venv-onnx"));
}
