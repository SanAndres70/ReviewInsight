using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Infrastructure.Services;

namespace SentimentApi.Tests;

public sealed class ReviewSourceRouterServiceTests
{
    [Fact]
    public async Task GetReviewsByUrlAsync_RoutesMvideoUrlsToMvideoService()
    {
        var mvideo = new StubMvideoSourceService();
        var eldorado = new EldoradoReviewSourceService();
        var router = new ReviewSourceRouterService(mvideo, eldorado);

        var result = await router.GetReviewsByUrlAsync(
            "https://www.mvideo.ru/products/test-100/reviews");

        Assert.Equal("mvideo", result.ProductName);
        Assert.Equal("https://www.mvideo.ru/products/test-100/reviews", mvideo.LastUrl);
    }

    [Fact]
    public async Task GetReviewsByUrlAsync_RoutesEldoradoUrlsToEldoradoService()
    {
        var mvideo = new StubMvideoSourceService();
        var eldorado = new EldoradoReviewSourceService();
        var router = new ReviewSourceRouterService(mvideo, eldorado);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            router.GetReviewsByUrlAsync(
                "https://www.eldorado.ru/cat/detail/ultra-hd-4k-led-televizor-50-hi-50u239msa/?show=response"));

        Assert.Contains("антибот", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(mvideo.LastUrl);
    }

    [Fact]
    public async Task GetReviewsByUrlAsync_RejectsUnsupportedHost()
    {
        var router = new ReviewSourceRouterService(new StubMvideoSourceService(), new EldoradoReviewSourceService());

        var exception = await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            router.GetReviewsByUrlAsync("https://example.com/product/1"));

        Assert.Contains("М.Видео", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Эльдорадо", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class StubMvideoSourceService : MvideoReviewSourceService
    {
        public StubMvideoSourceService()
            : base(
                new MvideoReviewsApiClient(new HttpClient(new StubHttpMessageHandler())),
                new MvideoProductMetadataClient(new HttpClient(new StubHttpMessageHandler())),
                new MvideoStoreAvailabilityClient(),
                new MvideoPlaywrightReviewSourceService(
                    new MvideoStoreAvailabilityClient()),
                Microsoft.Extensions.Logging.Abstractions.NullLogger<MvideoReviewSourceService>.Instance)
        {
        }

        public string? LastUrl { get; private set; }

        public override Task<ProductReviewSet> GetReviewsByUrlAsync(string url)
        {
            LastUrl = url;

            return Task.FromResult(new ProductReviewSet
            {
                ProductName = "mvideo",
                Url = url
            });
        }
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }
}
