using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Models.ML;
using ReviewInsight.Infrastructure.Models.ONNX;
using ReviewInsight.Infrastructure.Options;
using ReviewInsight.Infrastructure.Services.Interfaces;
using ReviewInsight.Application.Services.Interfaces;

namespace ReviewInsight.Infrastructure.Services;

public sealed class OnnxReviewSentimentService : IReviewSentimentService, IDisposable
{
    private static readonly string[] StrongPositiveMarkers =
    [
        "пушка", "огонь", "супер", "отлично", "всем спасибо", "доволен", "довольна",
        "одни плюсы", "только положительные эмоции", "нравится", "топ", "класс"
    ];

    private static readonly string[] StrongNegativeMarkers =
    [
        "не работает", "не советую", "ужас", "разочарован", "разочарована",
        "брак", "сломался", "сломалась", "отстой", "плохо", "не понравился",
        "не понравилась", "не пошло", "не определялся"
    ];

    private readonly ITextTokenizer _tokenizer;
    private readonly SentimentModelOptions _options;
    private readonly OnnxModelMetadata _metadata;
    private readonly InferenceSession _session;

    public OnnxReviewSentimentService(
        ITextTokenizer tokenizer,
        IOptions<SentimentModelOptions> options)
    {
        _tokenizer = tokenizer;
        _options = options.Value;

        var metadataPath = ResolvePath(_options.OnnxMetadataPath);
        if (!File.Exists(metadataPath))
            throw new FileNotFoundException("Файл model-info.json не найден.", metadataPath);

        _metadata = LoadMetadata(metadataPath);

        var modelPath = ResolvePath(_options.OnnxModelPath);
        if (!File.Exists(modelPath))
            throw new FileNotFoundException("Файл model.onnx не найден.", modelPath);

        _session = new InferenceSession(modelPath);
    }

    public ReviewAnalysis Analyze(string reviewText)
    {
        if (string.IsNullOrWhiteSpace(reviewText))
            throw new ArgumentException("Текст отзыва пуст.");

        var normalizedText = NormalizeText(reviewText);
        var tokenized = _tokenizer.Tokenize(normalizedText, _options.MaxSequenceLength);
        var logits = RunInference(tokenized);

        if (logits.Length == 0)
            throw new InvalidOperationException("ONNX модель вернула пустой результат.");

        var probabilities = Softmax(logits);
        var bestIndex = GetBestIndex(probabilities);
        var labelName = ResolveLabelName(bestIndex);
        var sentiment = MapSentimentLabel(labelName);
        var probability = probabilities[bestIndex];

        sentiment = ApplyStructuredRules(normalizedText, sentiment, ref probability);

        return new ReviewAnalysis
        {
            Text = reviewText,
            Sentiment = sentiment,
            Probability = probability
        };
    }

    public void Dispose()
    {
        _session.Dispose();
    }

    private float[] RunInference(OnnxTokenizationResult tokenized)
    {
        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor(
                "input_ids",
                new DenseTensor<long>(tokenized.InputIds, [1, tokenized.InputIds.Length])),

            NamedOnnxValue.CreateFromTensor(
                "attention_mask",
                new DenseTensor<long>(tokenized.AttentionMask, [1, tokenized.AttentionMask.Length]))
        };

        if (tokenized.TokenTypeIds is not null && _metadata.InputNames.Contains("token_type_ids", StringComparer.Ordinal))
        {
            inputs.Add(NamedOnnxValue.CreateFromTensor(
                "token_type_ids",
                new DenseTensor<long>(tokenized.TokenTypeIds, [1, tokenized.TokenTypeIds.Length])));
        }

        using var results = _session.Run(inputs);
        var logitsTensor = results.FirstOrDefault()?.AsEnumerable<float>().ToArray();

        if (logitsTensor is null)
            throw new InvalidOperationException("Не удалось прочитать logits из результата ONNX модели.");

        return logitsTensor;
    }

    private static OnnxModelMetadata LoadMetadata(string metadataPath)
    {
        var json = File.ReadAllText(metadataPath);
        var metadata = JsonSerializer.Deserialize<OnnxModelMetadata>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        return metadata ?? throw new InvalidOperationException("Не удалось прочитать model-info.json.");
    }

    private string ResolveLabelName(int index)
    {
        if (_metadata.Labels.TryGetValue(index.ToString(CultureInfo.InvariantCulture), out var label))
            return label;

        var orderedLabels = _metadata.Labels
            .OrderBy(pair => int.TryParse(pair.Key, out var numericKey) ? numericKey : int.MaxValue)
            .Select(pair => pair.Value)
            .ToList();

        if (index >= 0 && index < orderedLabels.Count)
            return orderedLabels[index];

        throw new InvalidOperationException($"Не удалось определить label для индекса {index}.");
    }

    private static SentimentLabel MapSentimentLabel(string labelName)
    {
        var normalized = labelName.Trim().ToLowerInvariant();

        return normalized switch
        {
            "positive" or "pos" or "label_2" => SentimentLabel.Positive,
            "negative" or "neg" or "label_1" => SentimentLabel.Negative,
            "neutral" or "uncertain" or "label_0" => SentimentLabel.Uncertain,
            _ when normalized.Contains("positive", StringComparison.Ordinal) => SentimentLabel.Positive,
            _ when normalized.Contains("negative", StringComparison.Ordinal) => SentimentLabel.Negative,
            _ when normalized.Contains("neutral", StringComparison.Ordinal) => SentimentLabel.Uncertain,
            _ => throw new InvalidOperationException($"Неизвестный label модели: {labelName}.")
        };
    }

    private static float[] Softmax(float[] logits)
    {
        var max = logits.Max();
        var exps = logits.Select(value => Math.Exp(value - max)).ToArray();
        var sum = exps.Sum();

        return exps.Select(value => (float)(value / sum)).ToArray();
    }

    private static int GetBestIndex(IReadOnlyList<float> values)
    {
        var bestIndex = 0;
        var bestValue = values[0];

        for (var i = 1; i < values.Count; i++)
        {
            if (values[i] <= bestValue)
                continue;

            bestIndex = i;
            bestValue = values[i];
        }

        return bestIndex;
    }

    private static string NormalizeText(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormC);
        normalized = normalized.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");

        return string.Join(" ", normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static SentimentLabel ApplyStructuredRules(string text, SentimentLabel modelSentiment, ref float probability)
    {
        var sections = ParseSections(text);
        var hasPros = HasMeaningfulSectionContent(sections.Pros) && !IsExplicitAbsence(sections.Pros);
        var hasCons = HasMeaningfulSectionContent(sections.Cons) && !IsExplicitAbsence(sections.Cons);

        var strongPositive = ContainsAny(text, StrongPositiveMarkers)
                             || ContainsAny(sections.Pros, StrongPositiveMarkers)
                             || ContainsAny(sections.Comment, StrongPositiveMarkers);

        var strongNegative = ContainsAny(text, StrongNegativeMarkers)
                             || ContainsAny(sections.Cons, StrongNegativeMarkers)
                             || ContainsAny(sections.Comment, StrongNegativeMarkers);

        if (modelSentiment == SentimentLabel.Uncertain)
        {
            if (hasPros && !hasCons && (strongPositive || IsShortStructuredReview(text)))
            {
                probability = Math.Max(probability, 0.85f);
                return SentimentLabel.Positive;
            }

            if (hasCons && !hasPros && (strongNegative || IsShortStructuredReview(text)))
            {
                probability = Math.Max(probability, 0.85f);
                return SentimentLabel.Negative;
            }
        }

        if (modelSentiment == SentimentLabel.Positive && hasCons && !IsExplicitAbsence(sections.Cons) && strongNegative)
        {
            probability = Math.Min(probability, 0.65f);
            return SentimentLabel.Uncertain;
        }

        if (modelSentiment == SentimentLabel.Negative && hasPros && !hasCons && strongPositive)
        {
            probability = Math.Min(probability, 0.65f);
            return SentimentLabel.Uncertain;
        }

        return modelSentiment;
    }

    private static bool ContainsAny(string? text, IEnumerable<string> markers)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        return markers.Any(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsShortStructuredReview(string text)
    {
        return text.Length <= 180
               && (text.Contains("Плюсы", StringComparison.OrdinalIgnoreCase)
                   || text.Contains("Минусы", StringComparison.OrdinalIgnoreCase)
                   || text.Contains("Комментарий", StringComparison.OrdinalIgnoreCase));
    }

    private static ReviewSections ParseSections(string text)
    {
        var pros = ExtractSection(text, "Плюсы", "Минусы", "Комментарий");
        var cons = ExtractSection(text, "Минусы", "Комментарий");
        var comment = ExtractSection(text, "Комментарий");

        return new ReviewSections(pros, cons, comment);
    }

    private static string ExtractSection(string text, string sectionName, params string[] nextSections)
    {
        var nextPattern = nextSections.Length == 0
            ? "$"
            : string.Join("|", nextSections.Select(Regex.Escape));

        var pattern = $@"(?:^|\s){Regex.Escape(sectionName)}\s+(.*?)(?=\s+(?:{nextPattern})\s+|$)";
        var match = Regex.Match(
            text,
            pattern,
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);

        return match.Success ? match.Groups[1].Value.Trim() : string.Empty;
    }

    private static bool HasMeaningfulSectionContent(string content)
    {
        return !string.IsNullOrWhiteSpace(content) && content.Trim().Length >= 3;
    }

    private static bool IsExplicitAbsence(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return false;

        var normalized = content.Trim().Trim('.', ',', ';', ':', '-', ' ');

        return normalized.Equals("нет", StringComparison.OrdinalIgnoreCase)
               || normalized.Equals("отсутствуют", StringComparison.OrdinalIgnoreCase)
               || normalized.Equals("отсутствует", StringComparison.OrdinalIgnoreCase)
               || normalized.Equals("не обнаружил", StringComparison.OrdinalIgnoreCase)
               || normalized.Equals("не обнаружено", StringComparison.OrdinalIgnoreCase)
               || normalized.Equals("никаких претензий", StringComparison.OrdinalIgnoreCase)
               || normalized.Equals("никаких", StringComparison.OrdinalIgnoreCase);
    }

    private static string ResolvePath(string relativeOrAbsolutePath)
    {
        if (Path.IsPathFullyQualified(relativeOrAbsolutePath))
            return relativeOrAbsolutePath;

        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, relativeOrAbsolutePath));
    }

    private sealed record ReviewSections(string Pros, string Cons, string Comment);
}
