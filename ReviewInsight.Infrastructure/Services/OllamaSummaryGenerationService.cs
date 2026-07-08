using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Models.ML;
using ReviewInsight.Infrastructure.Options;
using ReviewInsight.Application.Services.Interfaces;

namespace ReviewInsight.Infrastructure.Services;

public sealed partial class OllamaSummaryGenerationService : ISummaryGenerationService
{
    private const int MinSummaryLength = 180;
    private const int MaxSummaryLength = 1100;

    private readonly HttpClient _httpClient;
    private readonly SummaryGenerationOptions _options;
    private readonly ILogger<OllamaSummaryGenerationService> _logger;

    public OllamaSummaryGenerationService(
        HttpClient httpClient,
        IOptions<SummaryGenerationOptions> options,
        ILogger<OllamaSummaryGenerationService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        var timeoutSeconds = _options.TimeoutSeconds <= 0 ? 60 : _options.TimeoutSeconds;
        _httpClient.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
    }

    public async Task<SummaryGenerationResult> GenerateAsync(ProductAnalysisReport report, string fallbackSummary)
    {
        if (string.IsNullOrWhiteSpace(_options.Model) || string.IsNullOrWhiteSpace(_options.Endpoint))
            return BuildFallback(fallbackSummary);

        try
        {
            var generatedSummary = await GenerateSummaryWithRetryAsync(report);
            if (!IsAcceptableSummary(generatedSummary))
            {
                _logger.LogWarning(
                    "Ollama summary generation returned unusable content after retries. Rule-based summary will be used.");

                return BuildFallback(fallbackSummary);
            }

            return new SummaryGenerationResult
            {
                Summary = generatedSummary,
                Source = "LocalLlm"
            };
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or NotSupportedException or JsonException)
        {
            _logger.LogWarning(
                exception,
                "Ollama summary generation is unavailable. Rule-based summary will be used.");

            return BuildFallback(fallbackSummary);
        }
    }

    private string BuildPrompt(ProductAnalysisReport report)
    {
        var builder = new StringBuilder();
        var aspectInsightLimit = GetPositiveLimit(_options.MaxAspectInsights, 6);
        var representativeReviews = SelectRepresentativeReviews(report).ToList();
        var processedReviewsCount = report.ProcessedReviewsCount > 0 ? report.ProcessedReviewsCount : report.TotalReviews;

        builder.AppendLine("Верни строго JSON вида {\"summary\":\"...\"}.");
        builder.AppendLine("В поле summary напиши 4-6 содержательных предложений обычным русским текстом.");
        builder.AppendLine($"Длина summary должна быть примерно {MinSummaryLength}-{Math.Min(MaxSummaryLength, 750)} символов.");
        builder.AppendLine("Сделай вывод насыщенным: отдельно опиши общий настрой, сильные стороны, основные претензии и итоговый баланс.");
        builder.AppendLine("Не выдумывай среднюю оценку, баллы, проценты рейтинга, которых нет во входных данных.");
        builder.AppendLine("Не копируй входные строки дословно. Не перечисляй поля. Не используй Markdown, списки, английские слова и служебные названия секций.");
        builder.AppendLine();

        var tone = report.NegativeCount == 0 && report.PositiveCount > 0
            ? "воспринимается положительно"
            : report.PositiveCount > report.NegativeCount
                ? "в целом воспринимается положительно"
                : report.PositiveCount < report.NegativeCount
                    ? "в целом воспринимается скорее отрицательно"
                    : "получает смешанные оценки";

        builder.AppendLine($"Товар \"{report.ProductName}\" {tone}.");
        if (report.TotalReviews > processedReviewsCount)
        {
            builder.AppendLine(
                $"На странице всего отзывов: {report.TotalReviews}. Текстовых отзывов для анализа: {processedReviewsCount}.");
        }

        builder.AppendLine(
            $"Статистика по текстовым отзывам: {report.PositiveCount} положительных, {report.NegativeCount} отрицательных, " +
            $"{report.UncertainCount} неопределенных из {processedReviewsCount}.");
        builder.AppendLine($"Сильные стороны: {FormatList(report.AspectSummary.Pros, 5)}.");
        builder.AppendLine($"Проблемы: {FormatList(report.AspectSummary.Cons, 5)}.");
        builder.AppendLine($"Спорные моменты: {FormatList(report.AspectSummary.Controversial, 4)}.");
        builder.AppendLine();
        builder.AppendLine("Ключевые аспекты с балансом упоминаний:");
        foreach (var insight in report.AspectSummary.Insights.Take(aspectInsightLimit))
        {
            builder.AppendLine(
                $"- {insight.Aspect}: положительных {insight.PositiveMentions}, отрицательных {insight.NegativeMentions}, всего {insight.TotalMentions}");
        }

        builder.AppendLine();

        builder.AppendLine("Что хвалят пользователи:");
        foreach (var evidence in SelectAspectEvidence(report.AspectSummary.Insights, positive: true, 3))
        {
            builder.AppendLine($"- {evidence}");
        }

        builder.AppendLine();
        builder.AppendLine("На что жалуются пользователи:");
        foreach (var evidence in SelectAspectEvidence(report.AspectSummary.Insights, positive: false, 3))
        {
            builder.AppendLine($"- {evidence}");
        }

        if (representativeReviews.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("Репрезентативные отзывы:");
            foreach (var review in representativeReviews)
            {
                builder.AppendLine($"- {FormatReviewSnippet(review)}");
            }
        }

        return builder.ToString();
    }

    private string BuildRetryPrompt(ProductAnalysisReport report, string previousAttempt)
    {
        var builder = new StringBuilder();

        builder.AppendLine(BuildPrompt(report));
        builder.AppendLine();
        builder.AppendLine("Предыдущий вариант оказался слишком коротким или общим:");
        builder.AppendLine(previousAttempt);
        builder.AppendLine();
        builder.AppendLine("Сгенерируй новый вариант лучше.");
        builder.AppendLine($"Обязательно: 4-6 предложений и не меньше {MinSummaryLength} символов.");
        builder.AppendLine("Не пиши фразы вроде \"средняя оценка отрицательная\", \"итоговое summary\" или \"пользователи хвалят и жалуются\" без конкретики.");
        builder.AppendLine("Упомяни минимум 2 сильные стороны и минимум 2 проблемы, если они есть во входных данных.");

        return builder.ToString();
    }

    private static SummaryGenerationResult BuildFallback(string fallbackSummary)
    {
        return new SummaryGenerationResult
        {
            Summary = fallbackSummary,
            Source = "RuleBasedFallback"
        };
    }

    private IEnumerable<string> SelectAspectEvidence(
        IEnumerable<ProductAspectInsight> insights,
        bool positive,
        int take)
    {
        return insights
            .OrderByDescending(insight => positive ? insight.PositiveMentions : insight.NegativeMentions)
            .ThenByDescending(insight => insight.TotalMentions)
            .SelectMany(insight =>
            {
                var examples = positive ? insight.PositiveExamples : insight.NegativeExamples;
                return examples.Select(example => $"{insight.Aspect} - {TrimForPrompt(example)}");
            })
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(take);
    }

    private async Task<string> GenerateSummaryWithRetryAsync(ProductAnalysisReport report)
    {
        var firstAttempt = await SendGenerateRequestAsync(BuildPrompt(report), numPredict: 640);
        if (IsAcceptableSummary(firstAttempt))
            return firstAttempt;

        var retryPrompt = BuildRetryPrompt(report, firstAttempt);
        return await SendGenerateRequestAsync(retryPrompt, numPredict: 720);
    }

    private async Task<string> SendGenerateRequestAsync(string prompt, int numPredict)
    {
        var request = new OllamaGenerateRequest
        {
            Model = _options.Model,
            System =
                "Ты пишешь итоговые выводы по отзывам на товары на русском языке. " +
                "Тебе нужен только связный и содержательный summary без служебного текста.",
            Prompt = prompt,
            Format = "json",
            Think = false,
            Stream = false,
            Options = new OllamaRequestOptions
            {
                Temperature = 0.15,
                NumPredict = numPredict,
                NumContext = 6144
            }
        };

        using var response = await _httpClient.PostAsJsonAsync(_options.Endpoint, request);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "Ollama summary generation failed with status code {StatusCode}.",
                response.StatusCode);

            return string.Empty;
        }

        var payload = await response.Content.ReadFromJsonAsync<OllamaGenerateResponse>();
        return CleanResponse(payload?.Response);
    }

    private IEnumerable<ReviewAnalysis> SelectRepresentativeReviews(ProductAnalysisReport report)
    {
        var limit = GetPositiveLimit(_options.MaxReviewSnippets, 6);
        var result = new List<ReviewAnalysis>();

        AddReviewsBySentiment(result, report.Reviews, SentimentLabel.Negative, limit);
        AddReviewsBySentiment(result, report.Reviews, SentimentLabel.Positive, limit);
        AddReviewsBySentiment(result, report.Reviews, SentimentLabel.Uncertain, limit);

        return result
            .DistinctBy(review => review.Text)
            .Take(limit);
    }

    private static string FormatReviewSnippet(ReviewAnalysis review)
    {
        var sentimentLabel = review.Sentiment switch
        {
            SentimentLabel.Positive => "положительный",
            SentimentLabel.Negative => "отрицательный",
            _ => "нейтральный"
        };

        return $"{sentimentLabel} отзыв: {TrimForPrompt(review.Text)}";
    }

    private static void AddReviewsBySentiment(
        List<ReviewAnalysis> target,
        IEnumerable<ReviewAnalysis> reviews,
        SentimentLabel sentiment,
        int limit)
    {
        if (target.Count >= limit)
            return;

        var take = sentiment == SentimentLabel.Uncertain ? 1 : Math.Max(1, limit / 3);

        target.AddRange(reviews
            .Where(review => review.Sentiment == sentiment)
            .OrderByDescending(review => review.Probability)
            .Take(take));
    }

    private static string FormatList(IEnumerable<string> values, int take = 0)
    {
        var items = values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase);

        if (take > 0)
            items = items.Take(take);

        var list = items.ToList();
        return list.Count == 0 ? "нет" : string.Join(", ", list);
    }

    private static int GetPositiveLimit(int configuredValue, int fallback)
    {
        return configuredValue > 0 ? configuredValue : fallback;
    }

    private static string TrimForPrompt(string text)
    {
        var normalized = WhitespaceRegex().Replace(text, " ").Trim();

        const int maxLength = 240;
        if (normalized.Length <= maxLength)
            return normalized;

        var shortened = normalized[..maxLength];
        var lastWhitespace = shortened.LastIndexOf(' ');

        if (lastWhitespace > 0)
            shortened = shortened[..lastWhitespace];

        return shortened.Trim() + " ...";
    }

    private static string CleanResponse(string? response)
    {
        if (string.IsNullOrWhiteSpace(response))
            return string.Empty;

        var cleaned = ExtractSummaryFromJson(response) ?? response;

        cleaned = ThinkBlockRegex().Replace(cleaned, string.Empty);
        cleaned = CodeFenceRegex().Replace(cleaned, string.Empty);
        cleaned = WhitespaceRegex().Replace(cleaned, " ").Trim();

        var unclosedThinkIndex = cleaned.IndexOf("<think>", StringComparison.OrdinalIgnoreCase);
        if (unclosedThinkIndex >= 0)
            cleaned = cleaned[..unclosedThinkIndex].Trim();

        cleaned = TrimKnownPrefixes(cleaned);
        cleaned = cleaned.Trim(' ', '"', '\'', '«', '»');
        cleaned = cleaned.Replace("\\\"", "\"", StringComparison.Ordinal);

        var nestedSummary = ExtractSummaryFromJson(cleaned);
        if (!string.IsNullOrWhiteSpace(nestedSummary))
            cleaned = nestedSummary;

        const int maxLength = 1200;
        if (cleaned.Length <= maxLength)
            return cleaned;

        var shortened = cleaned[..maxLength];
        var lastSentenceEnd = Math.Max(
            shortened.LastIndexOf('.'),
            Math.Max(shortened.LastIndexOf('!'), shortened.LastIndexOf('?')));

        return lastSentenceEnd > 0
            ? shortened[..(lastSentenceEnd + 1)].Trim()
            : shortened.Trim() + "...";
    }

    private static string? ExtractSummaryFromJson(string response)
    {
        try
        {
            using var document = JsonDocument.Parse(response);
            if (document.RootElement.ValueKind == JsonValueKind.String)
                return ExtractSummaryFromJson(document.RootElement.GetString() ?? string.Empty);

            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            return document.RootElement.TryGetProperty("summary", out var summaryElement)
                ? summaryElement.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool IsAcceptableSummary(string summary)
    {
        if (string.IsNullOrWhiteSpace(summary))
            return false;

        if (summary.Length < MinSummaryLength || summary.Length > MaxSummaryLength)
            return false;

        if (GetSentenceCount(summary) < 4)
            return false;

        var forbiddenFragments = new[]
        {
            "{\"summary\"",
            "Товар:",
            "Всего отзывов:",
            "Положительных:",
            "Оценка тональности:",
            "Ключевые аспекты",
            "положительные фрагменты",
            "негативные фрагменты",
            "Репрезентативные очищенные отзывы",
            "Markdown",
            "summary",
            "средняя оценка",
            "итоговое summary",
            "общее впечатление:"
        };

        if (forbiddenFragments.Any(fragment => summary.Contains(fragment, StringComparison.OrdinalIgnoreCase)))
            return false;

        return !EnglishNoiseRegex().IsMatch(summary);
    }

    private static int GetSentenceCount(string text)
    {
        return SentenceBoundaryRegex()
            .Split(text)
            .Count(part => !string.IsNullOrWhiteSpace(part));
    }

    private static string TrimKnownPrefixes(string value)
    {
        var prefixes = new[]
        {
            "Итоговое summary:",
            "Summary:",
            "Итог:",
            "Ответ:"
        };

        foreach (var prefix in prefixes)
        {
            if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return value[prefix.Length..].Trim();
        }

        return value;
    }

    [GeneratedRegex("<think>.*?</think>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ThinkBlockRegex();

    [GeneratedRegex("```(?:json|text|markdown)?|```", RegexOptions.IgnoreCase)]
    private static partial Regex CodeFenceRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"\b(very|summary|markdown|positive|negative|neutral|review|reviews|aspect|key)\b", RegexOptions.IgnoreCase)]
    private static partial Regex EnglishNoiseRegex();

    [GeneratedRegex(@"[.!?]+")]
    private static partial Regex SentenceBoundaryRegex();

    private sealed class OllamaGenerateRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = "";

        [JsonPropertyName("system")]
        public string System { get; set; } = "";

        [JsonPropertyName("prompt")]
        public string Prompt { get; set; } = "";

        [JsonPropertyName("format")]
        public string Format { get; set; } = "";

        [JsonPropertyName("think")]
        public bool Think { get; set; }

        [JsonPropertyName("stream")]
        public bool Stream { get; set; }

        [JsonPropertyName("options")]
        public OllamaRequestOptions Options { get; set; } = new();
    }

    private sealed class OllamaRequestOptions
    {
        [JsonPropertyName("temperature")]
        public double Temperature { get; set; }

        [JsonPropertyName("num_predict")]
        public int NumPredict { get; set; }

        [JsonPropertyName("num_ctx")]
        public int NumContext { get; set; }
    }

    private sealed class OllamaGenerateResponse
    {
        [JsonPropertyName("response")]
        public string Response { get; set; } = "";
    }
}
