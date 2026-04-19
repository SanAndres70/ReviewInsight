using System.Text.RegularExpressions;
using HtmlAgilityPack;
using SentimentApi.Models.Domain;
using SentimentApi.Services.Interfaces;

namespace SentimentApi.Services;

public class MvideoReviewSourceService : IReviewSourceService
{
    private readonly HttpClient _httpClient;

    public MvideoReviewSourceService(HttpClient httpClient)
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

        var html = await _httpClient.GetStringAsync(reviewUrl);

        var document = new HtmlDocument();
        document.LoadHtml(html);

        var productName = ExtractProductName(document);
        var reviews = ExtractReviews(document);

        if (reviews.Count == 0)
            throw new KeyNotFoundException("Отзывы на странице М.Видео не найдены или не отданы в HTML.");

        return new ProductReviewSet
        {
            ProductName = productName,
            Url = reviewUrl,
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

    private static string ExtractProductName(HtmlDocument document)
    {
        var h1 = document.DocumentNode.SelectSingleNode("//h1");

        if (h1 is not null)
            return CleanText(h1.InnerText);

        var title = document.DocumentNode.SelectSingleNode("//title");

        if (title is not null)
        {
            var cleanTitle = CleanText(title.InnerText);
            return cleanTitle.Split(" - ")[0].Trim();
        }

        return "Товар М.Видео";
    }

    private static List<Review> ExtractReviews(HtmlDocument document)
    {
        var reviews = new List<Review>();
        var seen = new HashSet<string>();

        var nodes = document.DocumentNode
            .Descendants()
            .Where(node =>
                node.Name is "div" or "article" or "section" or "li")
            .Select(node => CleanText(node.InnerText))
            .Where(IsPotentialReviewText)
            .OrderBy(text => text.Length)
            .ToList();

        foreach (var text in nodes)
        {
            if (seen.Any(existing => existing.Contains(text) || text.Contains(existing)))
                continue;

            seen.Add(text);

            reviews.Add(new Review
            {
                Text = text,
                Source = "mvideo"
            });

            if (reviews.Count >= 20)
                break;
        }

        return reviews;
    }

    private static bool IsPotentialReviewText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        if (text.Length < 80 || text.Length > 3000)
            return false;

        if (IsPageChromeText(text))
            return false;

        var hasPlusMinus =
            text.Contains("Плюсы", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("Минусы", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("Достоинства", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("Недостатки", StringComparison.OrdinalIgnoreCase);

        var hasReviewLabel = Regex.IsMatch(
            text,
            @"(^|\s)(Отзыв|Комментарий)(\s|:|$)",
            RegexOptions.IgnoreCase);

        return hasPlusMinus || hasReviewLabel;
    }

    private static bool IsPageChromeText(string text)
    {
        return text.Contains("интернет-магазин", StringComparison.OrdinalIgnoreCase)
               || text.Contains("низкие цены", StringComparison.OrdinalIgnoreCase)
               || text.Contains("большой каталог", StringComparison.OrdinalIgnoreCase)
               || text.Contains("цифровой и бытовой техники", StringComparison.OrdinalIgnoreCase)
               || text.Contains("доставка по всей России", StringComparison.OrdinalIgnoreCase)
               || text.Contains("личный кабинет", StringComparison.OrdinalIgnoreCase)
               || text.Contains("корзина", StringComparison.OrdinalIgnoreCase);
    }

    private static string CleanText(string text)
    {
        var decoded = HtmlEntity.DeEntitize(text);

        return string.Join(
            " ",
            decoded
                .Replace("\n", " ")
                .Replace("\r", " ")
                .Replace("\t", " ")
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        ).Trim();
    }
}