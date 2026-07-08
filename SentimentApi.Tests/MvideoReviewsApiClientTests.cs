using System.Net;
using System.Text;
using ReviewInsight.Infrastructure.Services;

namespace SentimentApi.Tests;

public sealed class MvideoReviewsApiClientTests
{
    [Fact]
    public async Task GetReviewsByProductIdAsync_CombinesPagesAndPreservesTotalReviewEntries()
    {
        var handler = new StubHttpMessageHandler(request =>
        {
            var page = GetQueryParameter(request.RequestUri!, "page");

            return page switch
            {
                "1" => CreateJsonResponse("""
                    {
                      "body": {
                        "meta": { "totalCount": 3, "totalPages": 2 },
                        "reviews": [
                          { "benefits": "Тихий", "drawbacks": "", "text": "Хорошо охлаждает" },
                          { "benefits": "", "drawbacks": "", "text": "" }
                        ]
                      }
                    }
                    """),
                "2" => CreateJsonResponse("""
                    {
                      "body": {
                        "meta": { "totalCount": 3, "totalPages": 2 },
                        "reviews": [
                          { "benefits": "", "drawbacks": "Маркий корпус", "text": "В остальном норм" }
                        ]
                      }
                    }
                    """),
                _ => new HttpResponseMessage(HttpStatusCode.NotFound)
            };
        });

        var client = CreateClient(handler);

        var result = await client.GetReviewsByProductIdAsync("12345");

        Assert.Equal(3, result.TotalReviewEntries);
        Assert.Equal(2, result.Reviews.Count);
        Assert.Equal("Плюсы Тихий Комментарий Хорошо охлаждает", result.Reviews[0].Text);
        Assert.Equal("Минусы Маркий корпус Комментарий В остальном норм", result.Reviews[1].Text);
    }

    [Fact]
    public async Task GetReviewsByProductIdAsync_SkipsRatingOnlyReviews()
    {
        var handler = new StubHttpMessageHandler(_ => CreateJsonResponse("""
            {
              "body": {
                "meta": { "totalCount": 2, "totalPages": 1 },
                "reviews": [
                  { "benefits": "", "drawbacks": "", "text": "" },
                  { "benefits": "Удобный", "drawbacks": "", "text": "" }
                ]
              }
            }
            """));

        var client = CreateClient(handler);

        var result = await client.GetReviewsByProductIdAsync("12345");

        Assert.Equal(2, result.TotalReviewEntries);
        Assert.Single(result.Reviews);
        Assert.Equal("Плюсы Удобный", result.Reviews[0].Text);
    }

    [Fact]
    public async Task GetReviewsByProductIdAsync_DeduplicatesSameReviewText()
    {
        var handler = new StubHttpMessageHandler(_ => CreateJsonResponse("""
            {
              "body": {
                "meta": { "totalCount": 2, "totalPages": 1 },
                "reviews": [
                  { "benefits": "Тихий", "drawbacks": "", "text": "Хорошо охлаждает" },
                  { "benefits": "Тихий", "drawbacks": "", "text": "Хорошо охлаждает" }
                ]
              }
            }
            """));

        var client = CreateClient(handler);

        var result = await client.GetReviewsByProductIdAsync("12345");

        Assert.Equal(2, result.TotalReviewEntries);
        Assert.Single(result.Reviews);
    }

    [Fact]
    public async Task GetReviewsByProductIdAsync_StopsAtMaximumReviewLimit()
    {
        var handler = new StubHttpMessageHandler(request =>
        {
            var page = int.Parse(GetQueryParameter(request.RequestUri!, "page"));
            var reviews = string.Join(",",
                Enumerable.Range(1, 20)
                    .Select(index =>
                        $$"""
                          { "benefits": "Плюс {{page}}-{{index}}", "drawbacks": "", "text": "Комментарий {{page}}-{{index}}" }
                        """));

            var payload =
                $$"""
                {
                  "body": {
                    "meta": { "totalCount": 120, "totalPages": 6 },
                    "reviews": [{{reviews}}]
                  }
                }
                """;

            return CreateJsonResponse(payload);
        });

        var client = CreateClient(handler);

        var result = await client.GetReviewsByProductIdAsync("12345");

        Assert.Equal(120, result.TotalReviewEntries);
        Assert.Equal(100, result.Reviews.Count);
        Assert.Equal(5, handler.RequestedPages.Count);
    }

    [Fact]
    public async Task GetReviewsByProductIdAsync_ReturnsEmptyResult_WhenFirstApiCallReturnsNotFound()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var client = CreateClient(handler);

        var result = await client.GetReviewsByProductIdAsync("12345");

        Assert.Equal(0, result.TotalReviewEntries);
        Assert.Empty(result.Reviews);
    }

    [Fact]
    public async Task GetReviewsByProductIdAsync_ThrowsHttpRequestException_WhenApiReturnsBadGateway()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.BadGateway));
        var client = CreateClient(handler);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.GetReviewsByProductIdAsync("12345"));

        Assert.Equal(HttpStatusCode.BadGateway, exception.StatusCode);
        Assert.Contains("M.Video BFF недоступен", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetReviewsByProductIdAsync_ThrowsHttpRequestException_WhenApiReturnsForbidden()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        var client = CreateClient(handler);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.GetReviewsByProductIdAsync("12345"));

        Assert.Equal(HttpStatusCode.Forbidden, exception.StatusCode);
        Assert.Contains("заблокировал доступ", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static MvideoReviewsApiClient CreateClient(StubHttpMessageHandler handler)
    {
        var httpClient = new HttpClient(handler);
        return new MvideoReviewsApiClient(httpClient);
    }

    private static HttpResponseMessage CreateJsonResponse(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    private static string GetQueryParameter(Uri uri, string name)
    {
        var query = uri.Query.TrimStart('?');
        var pairs = query.Split('&', StringSplitOptions.RemoveEmptyEntries);

        foreach (var pair in pairs)
        {
            var parts = pair.Split('=', 2);
            if (parts.Length == 2 && string.Equals(parts[0], name, StringComparison.OrdinalIgnoreCase))
                return Uri.UnescapeDataString(parts[1]);
        }

        return string.Empty;
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responseFactory;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory)
        {
            _responseFactory = responseFactory;
        }

        public List<int> RequestedPages { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var page = GetQueryParameter(request.RequestUri!, "page");
            if (int.TryParse(page, out var pageNumber))
                RequestedPages.Add(pageNumber);

            return Task.FromResult(_responseFactory(request));
        }
    }
}
