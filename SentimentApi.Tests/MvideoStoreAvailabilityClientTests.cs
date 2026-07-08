using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Infrastructure.Options;
using ReviewInsight.Infrastructure.Services;

namespace SentimentApi.Tests;

public sealed class MvideoStoreAvailabilityClientTests
{
    [Fact]
    public void ParseAvailabilitySummary_ReadsShopPickupIdsAndCount()
    {
        var summary = MvideoStoreAvailabilityClient.ParseAvailabilitySummary("""
            {
              "body": {
                "pickupOptions": [
                  {
                    "type": "SHOP",
                    "deliveryDateMin": "2026-04-24",
                    "availablePickupObjectsCount": 3,
                    "availablePickupObjectsIds": ["S018", "S019", "S018"]
                  }
                ]
              }
            }
            """);

        Assert.Equal("SHOP", summary.AvailabilityType);
        Assert.Equal(3, summary.AvailableStoreCount);
        Assert.Equal("2026-04-24", summary.EarliestPickupDate);
        Assert.Equal(["S018", "S019"], summary.AvailableStoreIds);
    }

    [Fact]
    public void ParseStoreDirectoryPage_ReadsStoresAndPagination()
    {
        var page = MvideoStoreAvailabilityClient.ParseStoreDirectoryPage("""
            <div class="store-locator-result-list">
              <ul>
                <li class="store-locator-list-item" id="S018">
                  <div class="name">
                    <h3>м. «Алексеевская»</h3>
                    <p>Москва, пр-т Мира, д. 91, к. 1</p>
                  </div>
                  <div class="metro"><p>Алексеевская</p></div>
                  <div class="hours"><p><span>Круглосуточно</span></p></div>
                  <div class="store"><a href="/shops/S018">Подробнее</a></div>
                </li>
                <li class="store-locator-list-item" id="S019">
                  <div class="name">
                    <h3>м. «Калужская»</h3>
                    <p>Москва, ул. Обручева, д. 34/63</p>
                  </div>
                  <div class="metro"><p>Калужская</p></div>
                  <div class="hours"><p><span>10:00 - 22:00</span></p></div>
                  <div class="store"><a href="/shops/S019">Подробнее</a></div>
                </li>
              </ul>
            </div>
            <div class="pagination">
              <a href="/sitebuilder/blocks/browse/store/locator/storePickerList.json.jsp?page=2&amp;tab=list">2</a>
              <a href="/sitebuilder/blocks/browse/store/locator/storePickerList.json.jsp?page=6&amp;tab=list">6</a>
            </div>
            """);

        Assert.Equal(6, page.TotalPages);
        Assert.Equal(2, page.Stores.Count);

        var firstStore = page.Stores[0];
        Assert.Equal("S018", firstStore.StoreId);
        Assert.Equal("м. «Алексеевская»", firstStore.Name);
        Assert.Equal("Москва, пр-т Мира, д. 91, к. 1", firstStore.Address);
        Assert.Equal("Алексеевская", firstStore.Metro);
        Assert.Equal("Круглосуточно", firstStore.OpeningHours);
        Assert.Equal("https://www.mvideo.ru/shops/S018", firstStore.StoreUrl);
        Assert.True(firstStore.IsOpen24Hours);
    }

    [Fact]
    public async Task GetAvailabilityAsync_UsesMemoryCache_ForRepeatedRequests()
    {
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var client = new CountingAvailabilityClient(
            memoryCache,
            Microsoft.Extensions.Options.Options.Create(new MvideoStoreAvailabilityOptions
            {
                Enabled = true,
                AbsoluteExpirationMinutes = 60
            }));

        var uri = new Uri("https://www.mvideo.ru/products/test-product-123456");

        var first = await client.GetAvailabilityAsync(uri);
        var second = await client.GetAvailabilityAsync(uri);

        Assert.Equal(1, client.CallCount);
        Assert.NotSame(first, second);
        Assert.Equal(first.AvailableStoresCount, second.AvailableStoresCount);
        Assert.Equal(first.Stores[0].StoreId, second.Stores[0].StoreId);
    }

    [Fact]
    public async Task GetAvailabilityAsync_ReturnsEmptyResult_WhenDisabled()
    {
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var client = new CountingAvailabilityClient(
            memoryCache,
            Microsoft.Extensions.Options.Options.Create(new MvideoStoreAvailabilityOptions
            {
                Enabled = false,
                AbsoluteExpirationMinutes = 60
            }));

        var result = await client.GetAvailabilityAsync(new Uri("https://www.mvideo.ru/products/test-product-123456"));

        Assert.Equal(0, client.CallCount);
        Assert.Equal(0, result.AvailableStoresCount);
        Assert.Empty(result.Stores);
    }

    private sealed class CountingAvailabilityClient : MvideoStoreAvailabilityClient
    {
        public CountingAvailabilityClient(
            IMemoryCache memoryCache,
            IOptions<MvideoStoreAvailabilityOptions> options)
            : base(memoryCache, options)
        {
        }

        public int CallCount { get; private set; }

        protected override Task<MvideoStoreAvailabilityResult> GetAvailabilityCoreAsync(string productUrl)
        {
            CallCount++;

            return Task.FromResult(new MvideoStoreAvailabilityResult
            {
                AvailableStoresCount = 1,
                Stores =
                [
                    new StoreAvailability
                    {
                        StoreId = "S018",
                        Name = "Тестовый магазин"
                    }
                ]
            });
        }
    }
}
