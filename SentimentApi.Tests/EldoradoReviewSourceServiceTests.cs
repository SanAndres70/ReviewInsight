using ReviewInsight.Infrastructure.Services;

namespace SentimentApi.Tests;

public sealed class EldoradoReviewSourceServiceTests
{
    [Fact]
    public async Task GetReviewsByUrlAsync_ThrowsBadGatewayStyleException_ForEldoradoBlocker()
    {
        var service = new EldoradoReviewSourceService();

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.GetReviewsByUrlAsync("https://www.eldorado.ru/cat/detail/ultra-hd-4k-led-televizor-50-hi-50u239msa/?show=response"));

        Assert.Contains("антибот", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetReviewsByUrlAsync_Throws404StyleException_ForForeignHost()
    {
        var service = new EldoradoReviewSourceService();

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.GetReviewsByUrlAsync("https://www.mvideo.ru/products/test-100/reviews"));
    }
}
