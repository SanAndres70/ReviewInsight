using System.Net;
using HtmlAgilityPack;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Services.Interfaces;

namespace ReviewInsight.Infrastructure.Services;

public class DnsReviewSourceService : IReviewSourceService
{
    private readonly HttpClient _httpClient;

    public DnsReviewSourceService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<ProductReviewSet> GetReviewsByUrlAsync(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            throw new ArgumentException("Некорректная ссылка на товар.");

        if (!uri.Host.Contains("dns-shop.ru", StringComparison.OrdinalIgnoreCase))
            throw new KeyNotFoundException("Сейчас поддерживаются только ссылки на DNS.");

        var reviewUrl = BuildReviewUrl(uri);

        using var request = new HttpRequestMessage(HttpMethod.Get, reviewUrl)
        {
            Version = HttpVersion.Version11,
            VersionPolicy = HttpVersionPolicy.RequestVersionOrLower
        };

        request.Headers.Referrer = new Uri("https://www.dns-shop.ru/");

        var response = await _httpClient.SendAsync(request);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"DNS вернул ошибку при загрузке страницы отзывов: {(int)response.StatusCode} {response.ReasonPhrase}",
                null,
                response.StatusCode);
        }

        var html = await response.Content.ReadAsStringAsync();

        var document = new HtmlDocument();
        document.LoadHtml(html);

        var productName = ExtractProductName(document);
        var reviews = ExtractReviews(document);

        if (reviews.Count == 0)
            throw new KeyNotFoundException("Отзывы на странице DNS не найдены или страница загружается через JavaScript.");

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

        if (url.Contains("/product/opinion/", StringComparison.OrdinalIgnoreCase))
            return url;

        if (url.Contains("/product/", StringComparison.OrdinalIgnoreCase))
            return url.Replace("/product/", "/product/opinion/", StringComparison.OrdinalIgnoreCase);

        throw new ArgumentException("Ссылка не похожа на страницу товара DNS.");
    }

    private static string ExtractProductName(HtmlDocument document)
    {
        var h1 = document.DocumentNode.SelectSingleNode("//h1");

        if (h1 is not null)
            return CleanText(h1.InnerText);

        var title = document.DocumentNode.SelectSingleNode("//title");

        if (title is not null)
            return CleanText(title.InnerText)
                .Replace("Отзывы покупателей о", "", StringComparison.OrdinalIgnoreCase)
                .Trim();

        return "Товар DNS";
    }

    private static List<Review> ExtractReviews(HtmlDocument document)
    {
        var result = new List<Review>();
        var seen = new HashSet<string>();

        var nodes = document.DocumentNode
            .Descendants()
            .Where(node =>
            {
                var text = CleanText(node.InnerText);

                return text.Length is > 80 and < 5000
                       && (text.Contains("Достоинства", StringComparison.OrdinalIgnoreCase)
                           || text.Contains("Недостатки", StringComparison.OrdinalIgnoreCase)
                           || text.Contains("Комментарий", StringComparison.OrdinalIgnoreCase));
            })
            .OrderBy(node => CleanText(node.InnerText).Length)
            .ToList();

        foreach (var node in nodes)
        {
            var text = CleanText(node.InnerText);

            if (seen.Any(existing => existing.Contains(text) || text.Contains(existing)))
                continue;

            seen.Add(text);

            result.Add(new Review
            {
                Text = text,
                Source = "dns"
            });

            if (result.Count >= 20)
                break;
        }

        return result;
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