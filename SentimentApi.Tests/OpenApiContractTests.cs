using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SentimentApi.Tests;

public sealed class OpenApiContractTests : IClassFixture<SwaggerApplicationFactory>
{
    private readonly SwaggerApplicationFactory _factory;

    public OpenApiContractTests(SwaggerApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Swagger_Describes_ProductAnalysisResult_WithRequiredNormalizedFields()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
        var schemas = document.RootElement
            .GetProperty("components")
            .GetProperty("schemas");

        var productAnalysisResult = schemas.GetProperty("ProductAnalysisResult");
        var required = productAnalysisResult
            .GetProperty("required")
            .EnumerateArray()
            .Select(item => item.GetString())
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("productName", required);
        Assert.Contains("url", required);
        Assert.Contains("pros", required);
        Assert.Contains("cons", required);
        Assert.Contains("controversial", required);
        Assert.Contains("aspectInsights", required);
        Assert.Contains("summary", required);
        Assert.Contains("summarySource", required);
        Assert.Contains("cacheStatus", required);
        Assert.Contains("stores", required);
        Assert.Contains("reviews", required);

        var properties = productAnalysisResult.GetProperty("properties");
        Assert.Equal("integer", properties.GetProperty("totalReviews").GetProperty("type").GetString());
        Assert.Equal("integer", properties.GetProperty("processedReviewsCount").GetProperty("type").GetString());
        Assert.Equal("array", properties.GetProperty("stores").GetProperty("type").GetString());
        Assert.Equal("array", properties.GetProperty("reviews").GetProperty("type").GetString());
    }

    [Fact]
    public async Task Swagger_RequiresBearerOnlyForProtectedOperations()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
        var paths = document.RootElement.GetProperty("paths");

        Assert.False(paths.GetProperty("/api/auth/register").GetProperty("post").TryGetProperty("security", out _));
        Assert.False(paths.GetProperty("/api/auth/login").GetProperty("post").TryGetProperty("security", out _));
        Assert.False(paths.GetProperty("/api/client-config").GetProperty("get").TryGetProperty("security", out _));
        Assert.True(paths.GetProperty("/api/product/analyze-by-url").GetProperty("post").TryGetProperty("security", out _));
    }
}
