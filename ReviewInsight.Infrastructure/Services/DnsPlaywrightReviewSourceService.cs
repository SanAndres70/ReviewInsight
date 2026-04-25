using Microsoft.Playwright;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Services.Interfaces;

namespace ReviewInsight.Infrastructure.Services;

public class DnsPlaywrightReviewSourceService : IReviewSourceService
{
    public async Task<ProductReviewSet> GetReviewsByUrlAsync(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            throw new ArgumentException("Некорректная ссылка на товар.");

        if (!uri.Host.Contains("dns-shop.ru", StringComparison.OrdinalIgnoreCase))
            throw new KeyNotFoundException("Сейчас поддерживаются только ссылки на DNS.");

        var reviewUrl = BuildReviewUrl(uri);

        using var playwright = await Playwright.CreateAsync();

        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true
        });

        var page = await browser.NewPageAsync(new BrowserNewPageOptions
        {
            UserAgent = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36"
        });

        await page.GotoAsync(reviewUrl, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.NetworkIdle,
            Timeout = 30000
        });
        
        await page.WaitForTimeoutAsync(3000);

        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = "dns-debug.png",
            FullPage = true
        });

        var bodyText = await page.Locator("body").InnerTextAsync();
        await File.WriteAllTextAsync("dns-debug.txt", bodyText);

        var productName = await ExtractProductNameAsync(page);
        var reviews = await ExtractReviewsAsync(page);

        if (reviews.Count == 0)
            throw new KeyNotFoundException("Отзывы на странице DNS не найдены.");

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

    private static async Task<string> ExtractProductNameAsync(IPage page)
    {
        var h1 = await page.QuerySelectorAsync("h1");

        if (h1 is not null)
        {
            var text = await h1.InnerTextAsync();
            if (!string.IsNullOrWhiteSpace(text))
                return CleanText(text);
        }

        var title = await page.TitleAsync();
        return string.IsNullOrWhiteSpace(title) ? "Товар DNS" : CleanText(title);
    }

    private static async Task<List<Review>> ExtractReviewsAsync(IPage page)
    {
        var result = new List<Review>();
        var seen = new HashSet<string>();

        var elements = await page.QuerySelectorAllAsync("div, article, section, li");

        foreach (var element in elements)
        {
            var text = CleanText(await element.InnerTextAsync());

            if (!IsPotentialReview(text))
                continue;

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

    private static bool IsPotentialReview(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        if (text.Length < 60 || text.Length > 3000)
            return false;

        return text.Contains("Достоинства", StringComparison.OrdinalIgnoreCase)
               || text.Contains("Недостатки", StringComparison.OrdinalIgnoreCase)
               || text.Contains("Комментарий", StringComparison.OrdinalIgnoreCase);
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
}