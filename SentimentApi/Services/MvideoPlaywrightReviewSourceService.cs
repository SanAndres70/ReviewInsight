using Microsoft.Playwright;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SentimentApi.Models.Domain;
using SentimentApi.Services.Interfaces;

namespace SentimentApi.Services;

public class MvideoPlaywrightReviewSourceService : IReviewSourceService
{
    private const int ReviewsPerPage = 20;
    private const int MaxReviewsToAnalyze = 100;

    private static readonly string[] ReviewContainerSelectors =
    {
        "[data-testid*='review']",
        "[data-test-id*='review']",
        "[class*='review'][class*='item']",
        "[class*='Review'][class*='Item']",
        "[class*='review-card']",
        "[class*='ReviewCard']",
        "article[class*='review']",
        "article[data-testid*='review']"
    };

    private readonly HttpClient _httpClient;

    public MvideoPlaywrightReviewSourceService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<ProductReviewSet> GetReviewsByUrlAsync(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            throw new ArgumentException("Некорректная ссылка на товар.");

        if (!uri.Host.Contains("mvideo.ru", StringComparison.OrdinalIgnoreCase))
            throw new KeyNotFoundException("Сейчас поддерживаются только ссылки на М.Видео.");

        var reviewUrl = BuildReviewUrl(uri);
        var productId = ExtractProductId(uri);

        if (!string.IsNullOrWhiteSpace(productId))
        {
            var apiReviews = await TryGetReviewsFromApiAsync(productId);
            if (apiReviews.Reviews.Count > 0)
            {
                return new ProductReviewSet
                {
                    ProductName = BuildProductNameFromUrl(uri),
                    Url = reviewUrl,
                    TotalReviewEntries = apiReviews.TotalReviewEntries,
                    Reviews = apiReviews.Reviews
                };
            }
        }

        using var playwright = await Playwright.CreateAsync();

        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true
        });

        var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            Locale = "ru-RU",
            UserAgent = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36",
            ViewportSize = new ViewportSize
            {
                Width = 1440,
                Height = 1000
            }
        });

        var page = await context.NewPageAsync();

        await page.GotoAsync(reviewUrl, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = 30000
        });

        await page.WaitForTimeoutAsync(5000);

        await ScrollPageAsync(page);

        var productName = await ExtractProductNameAsync(page);
        var reviews = await ExtractReviewsAsync(page);

        if (reviews.Count == 0)
        {
            await page.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = "mvideo-debug.png",
                FullPage = true
            });

            var bodyText = await page.Locator("body").InnerTextAsync();
            await File.WriteAllTextAsync("mvideo-debug.txt", bodyText);

            throw new KeyNotFoundException("Отзывы на странице М.Видео не найдены. Созданы mvideo-debug.png и mvideo-debug.txt.");
        }

        return new ProductReviewSet
        {
            ProductName = productName,
            Url = reviewUrl,
            TotalReviewEntries = reviews.Count,
            Reviews = reviews
        };
    }

    private static string BuildReviewUrl(Uri uri)
    {
        var url = uri.ToString();

        if (url.Contains("/reviews", StringComparison.OrdinalIgnoreCase))
            return url;

        return url.TrimEnd('/') + "/reviews";
    }

    private async Task<ApiReviewFetchResult> TryGetReviewsFromApiAsync(string productId)
    {
        var result = new List<Review>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var currentPage = 1;
        var totalPages = 1;
        var totalReviewEntries = 0;

        while (currentPage <= totalPages && result.Count < MaxReviewsToAnalyze)
        {
            var endpoint =
                $"https://www.mvideo.ru/bff/reviews/aplaut?context=product&contextId={productId}&filter=&sort=helpfulness%3Adesc&page={currentPage}&perPage={ReviewsPerPage}";

            using var response = await _httpClient.GetAsync(endpoint);
            if (!response.IsSuccessStatusCode)
                break;

            var payload = await response.Content.ReadFromJsonAsync<MvideoReviewsApiResponse>();
            var body = payload?.Body;
            var reviews = body?.Reviews ?? [];
            totalReviewEntries = Math.Max(totalReviewEntries, body?.Meta?.TotalCount ?? body?.TotalNumber ?? 0);

            if (reviews.Count == 0 && currentPage == 1)
                break;

            foreach (var review in reviews)
            {
                var text = BuildReviewText(review);
                if (string.IsNullOrWhiteSpace(text) || !seen.Add(text))
                    continue;

                result.Add(new Review
                {
                    Text = text,
                    Source = "mvideo"
                });

                if (result.Count >= MaxReviewsToAnalyze)
                    break;
            }

            totalPages = Math.Max(body?.Meta?.TotalPages ?? 1, 1);
            currentPage++;
        }

        return new ApiReviewFetchResult(result, totalReviewEntries);
    }

    private static string ExtractProductId(Uri uri)
    {
        var match = Regex.Match(uri.AbsolutePath, @"-(\d+)(?:/reviews)?/?$", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : string.Empty;
    }

    private static string BuildProductNameFromUrl(Uri uri)
    {
        var segment = uri.AbsolutePath
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(part => part.Contains('-', StringComparison.Ordinal));

        if (string.IsNullOrWhiteSpace(segment))
            return "Товар М.Видео";

        var withoutId = Regex.Replace(segment, @"-\d+$", string.Empty);
        var decoded = Uri.UnescapeDataString(withoutId).Replace('-', ' ').Trim();

        return string.IsNullOrWhiteSpace(decoded)
            ? "Товар М.Видео"
            : decoded;
    }

    private static string BuildReviewText(MvideoApiReview review)
    {
        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(review.Benefits))
            parts.Add($"Плюсы {NormalizeApiText(review.Benefits)}");

        if (!string.IsNullOrWhiteSpace(review.Drawbacks))
            parts.Add($"Минусы {NormalizeApiText(review.Drawbacks)}");

        if (!string.IsNullOrWhiteSpace(review.Text))
            parts.Add($"Комментарий {NormalizeApiText(review.Text)}");

        return string.Join(" ", parts).Trim();
    }

    private static string NormalizeApiText(string text)
    {
        var normalized = text
            .Replace("&quot;", "\"", StringComparison.Ordinal)
            .Replace("<br>", " ", StringComparison.OrdinalIgnoreCase)
            .Replace("<br/>", " ", StringComparison.OrdinalIgnoreCase)
            .Replace("<br />", " ", StringComparison.OrdinalIgnoreCase);

        return CleanText(normalized);
    }

    private static async Task ScrollPageAsync(IPage page)
    {
        for (var i = 0; i < 5; i++)
        {
            await page.Mouse.WheelAsync(0, 1200);
            await page.WaitForTimeoutAsync(1000);
        }
    }

    private static async Task<string> ExtractProductNameAsync(IPage page)
    {
        var metaOgTitle = await page.QuerySelectorAsync("meta[property='og:title']");
        if (metaOgTitle is not null)
        {
            var content = await metaOgTitle.GetAttributeAsync("content");
            var cleaned = CleanProductName(content);
            if (!string.IsNullOrWhiteSpace(cleaned))
                return cleaned;
        }

        var metaTitle = await page.QuerySelectorAsync("meta[name='title']");
        if (metaTitle is not null)
        {
            var content = await metaTitle.GetAttributeAsync("content");
            var cleaned = CleanProductName(content);
            if (!string.IsNullOrWhiteSpace(cleaned))
                return cleaned;
        }

        var h1 = await page.QuerySelectorAsync("h1");
        if (h1 is not null)
        {
            var text = await h1.InnerTextAsync();
            var cleaned = CleanProductName(text);
            if (!string.IsNullOrWhiteSpace(cleaned) &&
                !string.Equals(cleaned, "Отзывы", StringComparison.OrdinalIgnoreCase))
                return cleaned;
        }

        var title = await page.TitleAsync();
        var fromTitle = CleanProductName(title);
        if (!string.IsNullOrWhiteSpace(fromTitle))
            return fromTitle;

        return "Товар М.Видео";
    }

    private static async Task<List<Review>> ExtractReviewsAsync(IPage page)
    {
        var result = new List<Review>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var selector in ReviewContainerSelectors)
        {
            var elements = await page.QuerySelectorAllAsync(selector);

            foreach (var element in elements)
            {
                var rawText = await TryGetInnerTextAsync(element);
                if (string.IsNullOrWhiteSpace(rawText))
                    continue;

                foreach (var text in ExtractReviewCandidates(rawText))
                {
                    if (!IsPotentialReview(text))
                        continue;

                    if (IsDuplicate(text, seen))
                        continue;

                    seen.Add(text);

                    result.Add(new Review
                    {
                        Text = text,
                        Source = "mvideo"
                    });

                    if (result.Count >= 20)
                        return result;
                }
            }
        }

        if (result.Count > 0)
            return result;

        var bodyText = await page.Locator("body").InnerTextAsync();
        foreach (var text in ExtractReviewCandidates(bodyText))
        {
            if (!IsPotentialReview(text) || IsDuplicate(text, seen))
                continue;

            seen.Add(text);
            result.Add(new Review
            {
                Text = text,
                Source = "mvideo"
            });

            if (result.Count >= 20)
                break;
        }

        return result;
    }

    private static async Task<string?> TryGetInnerTextAsync(IElementHandle element)
    {
        try
        {
            return await element.InnerTextAsync();
        }
        catch (PlaywrightException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static IEnumerable<string> ExtractReviewCandidates(string rawText)
    {
        var normalized = CleanText(rawText);
        var starts = Regex.Matches(
                normalized,
                @"(?=(?:Полезные\s+\d+\s+)?[А-ЯЁA-Z][А-ЯЁA-Za-zа-яё\-]+(?:\s+[А-ЯЁA-Z]\.){0,2}\s+\d{1,2}\s+[а-яё]+\s*,\s+\d{4}\s+[1-5]\s+(?:Плюсы|Минусы|Комментарий))",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
            .Select(match => match.Index)
            .Distinct()
            .OrderBy(index => index)
            .ToList();

        if (starts.Count == 0)
        {
            var single = CleanReviewText(normalized);
            if (!string.IsNullOrWhiteSpace(single))
                yield return single;

            yield break;
        }

        for (var i = 0; i < starts.Count; i++)
        {
            var start = starts[i];
            var end = i + 1 < starts.Count ? starts[i + 1] : normalized.Length;

            var block = normalized[start..end].Trim();
            var candidate = CleanReviewText(block);

            if (!string.IsNullOrWhiteSpace(candidate))
                yield return candidate;
        }
    }

    private static bool IsPotentialReview(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        if (text.Length < 25 || text.Length > 3000)
            return false;

        if (IsPageChromeText(text))
            return false;

        var hasStructuredSections = text.Contains("Плюсы", StringComparison.OrdinalIgnoreCase)
                                    || text.Contains("Минусы", StringComparison.OrdinalIgnoreCase)
                                    || text.Contains("Достоинства", StringComparison.OrdinalIgnoreCase)
                                    || text.Contains("Недостатки", StringComparison.OrdinalIgnoreCase)
                                    || text.Contains("Комментарий", StringComparison.OrdinalIgnoreCase);

        if (!hasStructuredSections)
            return false;

        var sections = ParseSections(text);

        return HasMeaningfulSectionContent(sections.Pros)
               || HasMeaningfulSectionContent(sections.Cons)
               || HasMeaningfulSectionContent(sections.Comment);
    }

    private static bool IsPageChromeText(string text)
    {
        var hasStatsSignature =
            text.Contains("рекомендуют этот товар", StringComparison.OrdinalIgnoreCase)
            || text.Contains("на основании", StringComparison.OrdinalIgnoreCase)
            || text.Contains("оценка", StringComparison.OrdinalIgnoreCase) && text.Contains("из 5", StringComparison.OrdinalIgnoreCase)
            || text.Contains("отзывов", StringComparison.OrdinalIgnoreCase) && text.Contains("%", StringComparison.OrdinalIgnoreCase);

        return hasStatsSignature
               || text.Contains("интернет-магазин", StringComparison.OrdinalIgnoreCase)
               || text.Contains("каталог", StringComparison.OrdinalIgnoreCase)
               || text.Contains("корзина", StringComparison.OrdinalIgnoreCase)
               || text.Contains("личный кабинет", StringComparison.OrdinalIgnoreCase)
               || text.Contains("доставка", StringComparison.OrdinalIgnoreCase)
               || text.Contains("самовывоз", StringComparison.OrdinalIgnoreCase)
               || text.Contains("оплата", StringComparison.OrdinalIgnoreCase)
               || text.Contains("оставить отзыв", StringComparison.OrdinalIgnoreCase)
               || text.Contains("спасибо за отзыв", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsDuplicate(string text, HashSet<string> seen)
    {
        return seen.Any(existing =>
            existing.Equals(text, StringComparison.OrdinalIgnoreCase)
            || existing.Contains(text, StringComparison.OrdinalIgnoreCase)
            || text.Contains(existing, StringComparison.OrdinalIgnoreCase));
    }

    private static string CleanText(string text)
    {
        return string.Join(
            " ",
            text
                .Replace("\n", " ")
                .Replace("\r", " ")
                .Replace("\t", " ")
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        ).Trim();
    }

    private static string CleanProductName(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var cleaned = CleanText(text);

        cleaned = Regex.Replace(
            cleaned,
            @"^Отзывы\s+о\s+товаре\s+",
            "",
            RegexOptions.IgnoreCase);

        cleaned = Regex.Replace(
            cleaned,
            @"\s*[-|]\s*М\.?Видео.*$",
            "",
            RegexOptions.IgnoreCase);

        cleaned = Regex.Replace(
            cleaned,
            @"\s*[-|]\s*отзывы.*$",
            "",
            RegexOptions.IgnoreCase);

        cleaned = Regex.Replace(
            cleaned,
            @"\s*[-|]\s*Отзывы.*$",
            "",
            RegexOptions.IgnoreCase);

        cleaned = cleaned.Trim();

        if (string.Equals(cleaned, "Отзывы", StringComparison.OrdinalIgnoreCase))
            return string.Empty;

        return cleaned;
    }

    private static string CleanReviewText(string text)
    {
        var cleaned = CleanText(text);

        cleaned = Regex.Replace(
            cleaned,
            @"^\s*Полезные\s+\d+\s+",
            "",
            RegexOptions.IgnoreCase);

        cleaned = Regex.Replace(
            cleaned,
            @"^\s*Популярный отзыв\s*\d+\s*",
            "",
            RegexOptions.IgnoreCase);

        cleaned = cleaned.Replace("Популярный отзыв", "", StringComparison.OrdinalIgnoreCase);

        cleaned = Regex.Replace(
            cleaned,
            @"^\s*[А-ЯЁA-Z][А-ЯЁA-Za-zа-яё\-\.\s]{0,40}\s+\d{1,2}\s+[а-яё]+\s*,\s+\d{4}\s+",
            "",
            RegexOptions.IgnoreCase);

        cleaned = Regex.Replace(
            cleaned,
            @"^\s*[1-5]\s+",
            "",
            RegexOptions.IgnoreCase);

        cleaned = Regex.Replace(
            cleaned,
            @"\s+\d+\s+\d+\s+Комментировать\s*$",
            "",
            RegexOptions.IgnoreCase);

        cleaned = Regex.Replace(
            cleaned,
            @"\s+\d+\s+\d+\s+Комментировать\b.*$",
            "",
            RegexOptions.IgnoreCase);

        cleaned = Regex.Replace(
            cleaned,
            @"\s+\d+\s+\d+\s*$",
            "",
            RegexOptions.IgnoreCase);

        cleaned = Regex.Replace(
            cleaned,
            @"\s+Комментировать\s*$",
            "",
            RegexOptions.IgnoreCase);

        cleaned = Regex.Replace(
            cleaned,
            @"\s+Показать\s+ещё.*$",
            "",
            RegexOptions.IgnoreCase);

        cleaned = Regex.Replace(
            cleaned,
            @"\s+[А-ЯA-Z][A-Za-zА-Яа-яЁё]+\s+Russia\s+\d{1,2}\s+[а-яё]+\s*,\s+\d{4}.*$",
            "",
            RegexOptions.IgnoreCase);

        var secondEntry = Regex.Match(
            cleaned,
            @"\s+[А-ЯЁA-Z][А-ЯЁA-Za-zа-яё\-\.\s]{0,40}\s+\d{1,2}\s+[а-яё]+\s*,\s+\d{4}\b",
            RegexOptions.IgnoreCase);

        if (secondEntry.Success && secondEntry.Index > 120)
        {
            cleaned = cleaned[..secondEntry.Index].Trim();
        }

        cleaned = Regex.Replace(
            cleaned,
            @"\b(Читать полностью|Полезный отзыв|Ответить)\b",
            "",
            RegexOptions.IgnoreCase);

        cleaned = Regex.Replace(cleaned, @"\s{2,}", " ");

        return cleaned.Trim();
    }

    private static ReviewSections ParseSections(string text)
    {
        var pros = ExtractSectionByAliases(
            text,
            ["Плюсы", "Достоинства"],
            ["Минусы", "Недостатки", "Комментарий"]);
        var cons = ExtractSectionByAliases(
            text,
            ["Минусы", "Недостатки"],
            ["Комментарий", "Плюсы", "Достоинства"]);
        var comment = ExtractSectionByAliases(
            text,
            ["Комментарий"],
            []);

        return new ReviewSections(pros, cons, comment);
    }

    private static string ExtractSectionByAliases(
        string text,
        string[] sectionNames,
        string[] nextSections)
    {
        var nextPattern = nextSections.Length == 0
            ? "$"
            : string.Join("|", nextSections.Select(Regex.Escape));
        var sectionPattern = string.Join("|", sectionNames.Select(Regex.Escape));

        var pattern = $@"(?:^|\s)(?:{sectionPattern})\s+(.*?)(?=\s+(?:{nextPattern})\s+|$)";
        var match = Regex.Match(
            text,
            pattern,
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);

        return match.Success ? match.Groups[1].Value.Trim() : string.Empty;
    }

    private static bool HasMeaningfulSectionContent(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return false;

        var normalized = content.Trim().Trim('.', ',', ';', ':', '-', ' ');

        return normalized.Length >= 3;
    }

    private sealed record ReviewSections(string Pros, string Cons, string Comment);
    private sealed record ApiReviewFetchResult(List<Review> Reviews, int TotalReviewEntries);

    private sealed class MvideoReviewsApiResponse
    {
        [JsonPropertyName("body")]
        public MvideoReviewsApiBody? Body { get; set; }
    }

    private sealed class MvideoReviewsApiBody
    {
        [JsonPropertyName("totalNumber")]
        public int TotalNumber { get; set; }

        [JsonPropertyName("meta")]
        public MvideoReviewsApiMeta? Meta { get; set; }

        [JsonPropertyName("reviews")]
        public List<MvideoApiReview> Reviews { get; set; } = [];
    }

    private sealed class MvideoReviewsApiMeta
    {
        [JsonPropertyName("totalCount")]
        public int TotalCount { get; set; }

        [JsonPropertyName("totalPages")]
        public int TotalPages { get; set; }
    }

    private sealed class MvideoApiReview
    {
        [JsonPropertyName("text")]
        public string Text { get; set; } = "";

        [JsonPropertyName("drawbacks")]
        public string Drawbacks { get; set; } = "";

        [JsonPropertyName("benefits")]
        public string Benefits { get; set; } = "";
    }
}
