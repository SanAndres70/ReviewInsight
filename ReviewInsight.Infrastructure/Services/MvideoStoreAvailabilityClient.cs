using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Infrastructure.Options;

namespace ReviewInsight.Infrastructure.Services;

public class MvideoStoreAvailabilityClient
{
    private const int DirectoryFetchDelayMs = 1500;
    private const int ProductLoadTimeoutMs = 30000;
    private const int SummaryWaitTimeoutMs = 8000;

    private readonly IMemoryCache? _memoryCache;
    private readonly MvideoStoreAvailabilityOptions _options;

    public MvideoStoreAvailabilityClient(
        IMemoryCache? memoryCache = null,
        IOptions<MvideoStoreAvailabilityOptions>? options = null)
    {
        _memoryCache = memoryCache;
        _options = options?.Value ?? new MvideoStoreAvailabilityOptions();
    }

    public async Task<MvideoStoreAvailabilityResult> GetAvailabilityAsync(Uri productUri)
    {
        if (!_options.Enabled)
            return new MvideoStoreAvailabilityResult();

        var productUrl = MvideoUrlHelper.NormalizeProductUrl(productUri);

        if (_memoryCache is not null
            && _memoryCache.TryGetValue(BuildCacheKey(productUrl), out MvideoStoreAvailabilityResult? cachedResult)
            && cachedResult is not null)
        {
            return CloneResult(cachedResult);
        }

        var result = await GetAvailabilityCoreAsync(productUrl);

        if (_memoryCache is not null)
        {
            _memoryCache.Set(
                BuildCacheKey(productUrl),
                CloneResult(result),
                new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow =
                        TimeSpan.FromMinutes(Math.Max(1, _options.AbsoluteExpirationMinutes))
                });
        }

        return result;
    }

    protected virtual async Task<MvideoStoreAvailabilityResult> GetAvailabilityCoreAsync(string productUrl)
    {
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
        var summary = await LoadAvailabilitySummaryAsync(page, productUrl);
        if (summary.AvailableStoreIds.Count == 0)
            return new MvideoStoreAvailabilityResult();

        var directory = await LoadStoreDirectoryAsync(page);
        var storesById = directory
            .GroupBy(store => store.StoreId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        var stores = summary.AvailableStoreIds
            .Select(storeId => MapStore(summary, storeId, storesById))
            .ToList();

        return new MvideoStoreAvailabilityResult
        {
            AvailableStoresCount = Math.Max(summary.AvailableStoreCount, stores.Count),
            Stores = stores
        };
    }

    private static string BuildCacheKey(string productUrl)
    {
        return $"mvideo-store-availability::{productUrl.ToLowerInvariant()}";
    }

    private static MvideoStoreAvailabilityResult CloneResult(MvideoStoreAvailabilityResult result)
    {
        return new MvideoStoreAvailabilityResult
        {
            AvailableStoresCount = result.AvailableStoresCount,
            Stores = result.Stores
                .Select(store => new StoreAvailability
                {
                    StoreId = store.StoreId,
                    Name = store.Name,
                    Address = store.Address,
                    Metro = store.Metro,
                    OpeningHours = store.OpeningHours,
                    EarliestPickupDate = store.EarliestPickupDate,
                    AvailabilityType = store.AvailabilityType,
                    StoreUrl = store.StoreUrl,
                    IsOpen24Hours = store.IsOpen24Hours
                })
                .ToList()
        };
    }

    private static async Task<MvideoAvailabilitySummary> LoadAvailabilitySummaryAsync(IPage page, string productUrl)
    {
        await page.GotoAsync(productUrl, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = ProductLoadTimeoutMs
        });

        var summaryResponse = await TryWaitForSummaryResponseAsync(page);

        if (summaryResponse is null)
        {
            foreach (var selector in new[] { "text=Наличие", "text=Наличие в магазинах", "text=Самовывоз" })
            {
                try
                {
                    var locator = page.Locator(selector).First;
                    if (await locator.CountAsync() == 0)
                        continue;

                    var responseTask = page.WaitForResponseAsync(
                        response => IsAvailabilitySummaryResponse(response),
                        new PageWaitForResponseOptions
                        {
                            Timeout = SummaryWaitTimeoutMs
                        });

                    await locator.ClickAsync(new LocatorClickOptions
                    {
                        Timeout = 3000
                    });

                    summaryResponse = await responseTask;
                    break;
                }
                catch
                {
                }
            }
        }

        if (summaryResponse is null)
            return new MvideoAvailabilitySummary();

        var payload = await summaryResponse.TextAsync();
        return ParseAvailabilitySummary(payload);
    }

    private static async Task<IResponse?> TryWaitForSummaryResponseAsync(IPage page)
    {
        try
        {
            return await page.WaitForResponseAsync(
                response => IsAvailabilitySummaryResponse(response),
                new PageWaitForResponseOptions
                {
                    Timeout = SummaryWaitTimeoutMs
                });
        }
        catch
        {
            return null;
        }
    }

    private static bool IsAvailabilitySummaryResponse(IResponse response)
    {
        return response.Status == 200
               && response.Url.Contains("/bff/handover-options/summary", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<List<MvideoStoreDirectoryItem>> LoadStoreDirectoryAsync(IPage page)
    {
        await page.GotoAsync("https://www.mvideo.ru/shops/store-list?from=header", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = ProductLoadTimeoutMs
        });

        await page.WaitForTimeoutAsync(DirectoryFetchDelayMs);

        var firstPageHtml = await page.ContentAsync();
        var firstPage = ParseStoreDirectoryPage(firstPageHtml);
        var stores = new Dictionary<string, MvideoStoreDirectoryItem>(StringComparer.OrdinalIgnoreCase);

        foreach (var store in firstPage.Stores)
            stores[store.StoreId] = store;

        for (var pageNumber = 2; pageNumber <= firstPage.TotalPages; pageNumber++)
        {
            var relativeUrl = $"/sitebuilder/blocks/browse/store/locator/storePickerList.json.jsp?page={pageNumber}&tab=list";

            string html;
            try
            {
                html = await page.EvaluateAsync<string>(
                    "(url) => fetch(url, { credentials: 'include' }).then(response => response.text())",
                    relativeUrl);
            }
            catch
            {
                continue;
            }

            var parsedPage = ParseStoreDirectoryPage(html);
            foreach (var store in parsedPage.Stores)
                stores[store.StoreId] = store;
        }

        return stores.Values.ToList();
    }

    internal static MvideoAvailabilitySummary ParseAvailabilitySummary(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new MvideoAvailabilitySummary();

        var payload = JsonSerializer.Deserialize<MvideoAvailabilitySummaryResponse>(json);
        var shopOption = payload?.Body?.PickupOptions?
            .FirstOrDefault(option => string.Equals(option.Type, "SHOP", StringComparison.OrdinalIgnoreCase));

        if (shopOption is null)
            return new MvideoAvailabilitySummary();

        return new MvideoAvailabilitySummary
        {
            AvailabilityType = shopOption.Type ?? string.Empty,
            AvailableStoreCount = shopOption.AvailablePickupObjectsCount,
            EarliestPickupDate = shopOption.DeliveryDateMin ?? string.Empty,
            AvailableStoreIds = shopOption.AvailablePickupObjectsIds?
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? []
        };
    }

    internal static MvideoStoreDirectoryPage ParseStoreDirectoryPage(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return new MvideoStoreDirectoryPage();

        var document = new HtmlDocument();
        document.LoadHtml(html);

        var storeNodes = document.DocumentNode.SelectNodes("//li[contains(@class,'store-locator-list-item')]");
        var stores = new List<MvideoStoreDirectoryItem>();

        if (storeNodes is not null)
        {
            foreach (var storeNode in storeNodes)
            {
                var storeId = storeNode.GetAttributeValue("id", string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(storeId))
                    continue;

                var name = NormalizeText(
                    storeNode.SelectSingleNode(".//div[contains(@class,'name')]//h3")?.InnerText);
                var address = NormalizeText(
                    storeNode.SelectSingleNode(".//div[contains(@class,'name')]//p")?.InnerText);
                var metro = NormalizeText(
                    storeNode.SelectSingleNode(".//div[contains(@class,'metro')]//p")?.InnerText);
                var openingHours = NormalizeText(
                    storeNode.SelectSingleNode(".//div[contains(@class,'hours')]//span")?.InnerText
                    ?? storeNode.SelectSingleNode(".//div[contains(@class,'hours')]//p")?.InnerText);
                var href = storeNode.SelectSingleNode(".//a[contains(@href,'/shops/')]")
                    ?.GetAttributeValue("href", string.Empty)
                    ?? string.Empty;

                stores.Add(new MvideoStoreDirectoryItem
                {
                    StoreId = storeId,
                    Name = name,
                    Address = address,
                    Metro = metro,
                    OpeningHours = openingHours,
                    StoreUrl = string.IsNullOrWhiteSpace(href)
                        ? $"https://www.mvideo.ru/shops/{storeId}"
                        : BuildAbsoluteUrl(href),
                    IsOpen24Hours = name.Contains("24 часа", StringComparison.OrdinalIgnoreCase)
                                    || openingHours.Contains("круглосуточ", StringComparison.OrdinalIgnoreCase)
                });
            }
        }

        var totalPages = ExtractMaxPageNumber(html);

        return new MvideoStoreDirectoryPage
        {
            TotalPages = Math.Max(totalPages, 1),
            Stores = stores
        };
    }

    private static StoreAvailability MapStore(
        MvideoAvailabilitySummary summary,
        string storeId,
        IReadOnlyDictionary<string, MvideoStoreDirectoryItem> storesById)
    {
        if (!storesById.TryGetValue(storeId, out var store))
        {
            return new StoreAvailability
            {
                StoreId = storeId,
                StoreUrl = $"https://www.mvideo.ru/shops/{storeId}",
                MapQuery = $"М.Видео {storeId}",
                AvailabilityType = summary.AvailabilityType,
                EarliestPickupDate = summary.EarliestPickupDate
            };
        }

        return new StoreAvailability
        {
            StoreId = store.StoreId,
            Name = store.Name,
            Address = store.Address,
            Metro = store.Metro,
            OpeningHours = store.OpeningHours,
            StoreUrl = store.StoreUrl,
            MapQuery = BuildMapQuery(store),
            AvailabilityType = summary.AvailabilityType,
            EarliestPickupDate = summary.EarliestPickupDate,
            IsOpen24Hours = store.IsOpen24Hours
        };
    }

    private static string BuildMapQuery(MvideoStoreDirectoryItem store)
    {
        var parts = new[] { "М.Видео", store.Address, store.Metro }
            .Where(part => !string.IsNullOrWhiteSpace(part));

        return string.Join(", ", parts);
    }

    private static int ExtractMaxPageNumber(string html)
    {
        var matches = Regex.Matches(
            html,
            @"storePickerList\.json\.jsp\?page=(\d+)&amp;tab=list",
            RegexOptions.IgnoreCase);

        if (matches.Count == 0)
            return 1;

        return matches
            .Select(match => int.TryParse(match.Groups[1].Value, out var page) ? page : 1)
            .Max();
    }

    private static string BuildAbsoluteUrl(string href)
    {
        return href.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            ? href
            : $"https://www.mvideo.ru{href}";
    }

    private static string NormalizeText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        return HtmlEntity.DeEntitize(text)
            .Replace("\n", " ")
            .Replace("\r", " ")
            .Replace("\t", " ")
            .Replace("« ", "«")
            .Replace(" »", "»");
    }

    internal sealed class MvideoAvailabilitySummary
    {
        public string AvailabilityType { get; set; } = string.Empty;
        public int AvailableStoreCount { get; set; }
        public string EarliestPickupDate { get; set; } = string.Empty;
        public List<string> AvailableStoreIds { get; set; } = [];
    }

    internal sealed class MvideoStoreDirectoryPage
    {
        public int TotalPages { get; set; }
        public List<MvideoStoreDirectoryItem> Stores { get; set; } = [];
    }

    internal sealed class MvideoStoreDirectoryItem
    {
        public string StoreId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string Metro { get; set; } = string.Empty;
        public string OpeningHours { get; set; } = string.Empty;
        public string StoreUrl { get; set; } = string.Empty;
        public bool IsOpen24Hours { get; set; }
    }

    public sealed class MvideoStoreAvailabilityResult
    {
        public int AvailableStoresCount { get; set; }
        public List<StoreAvailability> Stores { get; set; } = [];
    }

    private sealed class MvideoAvailabilitySummaryResponse
    {
        [JsonPropertyName("body")]
        public MvideoAvailabilitySummaryBody? Body { get; set; }
    }

    private sealed class MvideoAvailabilitySummaryBody
    {
        [JsonPropertyName("pickupOptions")]
        public List<MvideoPickupOption>? PickupOptions { get; set; }
    }

    private sealed class MvideoPickupOption
    {
        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("deliveryDateMin")]
        public string? DeliveryDateMin { get; set; }

        [JsonPropertyName("availablePickupObjectsCount")]
        public int AvailablePickupObjectsCount { get; set; }

        [JsonPropertyName("availablePickupObjectsIds")]
        public List<string>? AvailablePickupObjectsIds { get; set; }
    }
}
