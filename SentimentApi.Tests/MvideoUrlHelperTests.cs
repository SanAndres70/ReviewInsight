using ReviewInsight.Infrastructure.Services;

namespace SentimentApi.Tests;

public sealed class MvideoUrlHelperTests
{
    [Theory]
    [InlineData(
        "https://www.mvideo.ru/products/holodilnik-lg-gc-b509secl-20000001",
        "https://www.mvideo.ru/products/holodilnik-lg-gc-b509secl-20000001/reviews")]
    [InlineData(
        "https://www.mvideo.ru/products/holodilnik-lg-gc-b509secl-20000001/reviews",
        "https://www.mvideo.ru/products/holodilnik-lg-gc-b509secl-20000001/reviews")]
    public void BuildReviewUrl_ReturnsNormalizedReviewUrl(string sourceUrl, string expectedUrl)
    {
        var uri = new Uri(sourceUrl);

        var result = MvideoUrlHelper.BuildReviewUrl(uri);

        Assert.Equal(expectedUrl, result);
    }

    [Theory]
    [InlineData(
        "https://www.mvideo.ru/products/holodilnik-lg-gc-b509secl-20000001?utm_source=test#reviews",
        "https://www.mvideo.ru/products/holodilnik-lg-gc-b509secl-20000001")]
    [InlineData(
        "HTTPS://WWW.MVIDEO.RU/products/holodilnik-lg-gc-b509secl-20000001/reviews/?page=2",
        "https://www.mvideo.ru/products/holodilnik-lg-gc-b509secl-20000001")]
    public void NormalizeProductUrl_RemovesReviewsQueryFragmentAndNormalizesCase(
        string sourceUrl,
        string expectedUrl)
    {
        var uri = new Uri(sourceUrl);

        var result = MvideoUrlHelper.NormalizeProductUrl(uri);

        Assert.Equal(expectedUrl, result);
    }

    [Theory]
    [InlineData(
        "https://www.mvideo.ru/products/holodilnik-lg-gc-b509secl-20000001",
        "20000001")]
    [InlineData(
        "https://www.mvideo.ru/products/holodilnik-lg-gc-b509secl-20000001/reviews",
        "20000001")]
    [InlineData(
        "https://www.mvideo.ru/products/holodilnik-lg-gc-b509secl",
        "")]
    public void ExtractProductId_ReturnsIdOnlyWhenPresent(string sourceUrl, string expectedId)
    {
        var uri = new Uri(sourceUrl);

        var result = MvideoUrlHelper.ExtractProductId(uri);

        Assert.Equal(expectedId, result);
    }

    [Theory]
    [InlineData(
        "https://www.mvideo.ru/products/holodilnik-lg-gc-b509secl-20000001",
        "Холодильник LG GC B509SECL")]
    [InlineData(
        "https://www.mvideo.ru/products/naushniki-sony-wh-1000xm5-30012345/reviews",
        "Наушники Sony WH 1000XM5")]
    [InlineData(
        "https://www.mvideo.ru/products/stiralnaya-mashina-bosch-wgg244f0me-20012345",
        "Стиральная машина Bosch WGG244F0ME")]
    [InlineData(
        "https://www.mvideo.ru/products/holodilnik-mnogodvernyi-haier-hb18fgsaaaru-20051978/reviews",
        "Холодильник многодверный Haier HB18FGSAAARU")]
    [InlineData(
        "https://www.mvideo.ru/products/besprovodnaya-akustika-elfy-epa-power-bl-m-400194760/reviews",
        "Беспроводная акустика Elfy EPA Power BL M")]
    [InlineData(
        "https://www.mvideo.ru/products/naushniki-vnutrikanalnye-bluetooth-elfy-epa-overall-wh-m-400195869/reviews",
        "Наушники внутриканальные Bluetooth Elfy EPA Overall WH M")]
    [InlineData(
        "https://www.mvideo.ru/",
        "Товар М.Видео")]
    public void BuildProductNameFromUrl_ReturnsHumanReadableName(string sourceUrl, string expectedName)
    {
        var uri = new Uri(sourceUrl);

        var result = MvideoUrlHelper.BuildProductNameFromUrl(uri);

        Assert.Equal(expectedName, result);
    }

    [Theory]
    [InlineData(
        "Отзывы о товаре Холодильник LG GC-B509SECL - М.Видео",
        "Холодильник LG GC-B509SECL")]
    [InlineData(
        "Пылесос Dyson V15 Detect | отзывы покупателей",
        "Пылесос Dyson V15 Detect")]
    [InlineData("Отзывы", "")]
    public void CleanProductName_RemovesReviewChrome(string rawText, string expectedName)
    {
        var result = MvideoUrlHelper.CleanProductName(rawText);

        Assert.Equal(expectedName, result);
    }
}
