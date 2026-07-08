using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SentimentApi.Tests;

public sealed class ClientUiIntegrationTests : IClassFixture<SwaggerApplicationFactory>
{
    private readonly SwaggerApplicationFactory _factory;

    public ClientUiIntegrationTests(SwaggerApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task DemoRoute_RedirectsToStaticPage()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync("/demo");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/demo/index.html", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task DemoStaticPage_IsServed()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/demo/index.html");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("ReviewInsight Demo", html);
        Assert.Contains("store-map", html);
    }

    [Fact]
    public async Task ClientConfig_ReturnsUiSettingsContract()
    {
        using var client = _factory.CreateClient();

        var payload = await client.GetFromJsonAsync<ClientConfigResponse>("/api/client-config");

        Assert.NotNull(payload);
        Assert.False(payload.HasYandexMapsApiKey);
        Assert.True(payload.MaxStoresOnMap > 0);
    }

    private sealed class ClientConfigResponse
    {
        public string YandexMapsApiKey { get; set; } = string.Empty;
        public bool HasYandexMapsApiKey { get; set; }
        public int MaxStoresOnMap { get; set; }
    }
}
