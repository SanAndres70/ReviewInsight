using System.Text.Json;
using Microsoft.ML.OnnxRuntime;
using SentimentModelTrainer.Models;

namespace SentimentModelTrainer.Services;

public sealed class OnnxModelValidator
{
    public void ValidateArtifacts(string outputDir, int expectedMaxSequenceLength)
    {
        Console.WriteLine();
        Console.WriteLine("Проверка артефактов...");

        var expectedFiles = new[] { "model.onnx", "tokenizer.json", "tokenizer_config.json", "config.json", "export-metadata.json" };
        foreach (var file in expectedFiles)
        {
            var path = Path.Combine(outputDir, file);
            if (File.Exists(path))
            {
                var size = new FileInfo(path).Length;
                Console.WriteLine($"  OK {file} ({size / 1024} KB)");
            }
            else
            {
                Console.WriteLine($"  MISSING {file} - НЕ НАЙДЕН");
            }
        }

        ValidateModel(outputDir, expectedMaxSequenceLength);
    }

    public ExportMetadata LoadExportMetadata(string outputDir)
    {
        var metadataPath = Path.Combine(outputDir, "export-metadata.json");
        if (!File.Exists(metadataPath))
            throw new FileNotFoundException("Не найден export-metadata.json.", metadataPath);

        var json = File.ReadAllText(metadataPath);
        var metadata = JsonSerializer.Deserialize<ExportMetadata>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (metadata is null)
            throw new InvalidOperationException("Не удалось прочитать export-metadata.json.");

        return metadata;
    }

    public void SaveModelInfo(string modelId, string outputDir, int maxSequenceLength)
    {
        var metadata = LoadExportMetadata(outputDir);

        var info = new
        {
            modelId,
            downloadedAt = DateTime.UtcNow,
            onnxPath = Path.Combine(outputDir, "model.onnx"),
            tokenizerPath = outputDir,
            labels = metadata.Labels,
            inputNames = metadata.InputNames,
            maxSequenceLength
        };

        var infoPath = Path.Combine(outputDir, "model-info.json");
        var json = JsonSerializer.Serialize(info, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(infoPath, json);
        Console.WriteLine($"Сохранена информация о модели: {infoPath}");
    }

    private void ValidateModel(string outputDir, int expectedMaxSequenceLength)
    {
        var metadata = LoadExportMetadata(outputDir);
        var modelPath = Path.Combine(outputDir, "model.onnx");

        if (!File.Exists(modelPath))
            throw new FileNotFoundException("Файл ONNX-модели не найден после экспорта.", modelPath);

        using var session = new InferenceSession(modelPath);

        Console.WriteLine();
        Console.WriteLine("Валидация ONNX модели:");

        var inputNames = session.InputMetadata.Keys.ToHashSet(StringComparer.Ordinal);
        foreach (var requiredInput in metadata.InputNames)
        {
            if (!inputNames.Contains(requiredInput))
                throw new InvalidOperationException($"ONNX-модель не содержит ожидаемый вход '{requiredInput}'.");
        }

        foreach (var input in session.InputMetadata)
        {
            var shape = string.Join(", ", input.Value.Dimensions.Select(d => d.ToString()));
            Console.WriteLine($"  Input: {input.Key} -> [{shape}]");
        }

        foreach (var output in session.OutputMetadata)
        {
            var shape = string.Join(", ", output.Value.Dimensions.Select(d => d.ToString()));
            Console.WriteLine($"  Output: {output.Key} -> [{shape}]");
        }

        if (metadata.MaxSequenceLength != expectedMaxSequenceLength)
            throw new InvalidOperationException(
                $"Неконсистентный maxSequenceLength: metadata={metadata.MaxSequenceLength}, expected={expectedMaxSequenceLength}.");

        if (metadata.Labels.Count == 0)
            throw new InvalidOperationException("В metadata не найдено ни одного label.");

        Console.WriteLine($"  Labels: {string.Join(", ", metadata.Labels)}");
        Console.WriteLine("Валидация ONNX завершена.");
    }
}
