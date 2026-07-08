using Microsoft.Extensions.Logging;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Services.Interfaces;

namespace ReviewInsight.Infrastructure.Services;

public class MvideoReviewSourceService : IReviewSourceService
{
    private readonly MvideoReviewsApiClient _apiClient;
    private readonly MvideoProductMetadataClient _productMetadataClient;
    private readonly MvideoStoreAvailabilityClient _storeAvailabilityClient;
    private readonly MvideoPlaywrightReviewSourceService _playwrightFallbackService;
    private readonly ILogger<MvideoReviewSourceService> _logger;

    public MvideoReviewSourceService(
        MvideoReviewsApiClient apiClient,
        MvideoProductMetadataClient productMetadataClient,
        MvideoStoreAvailabilityClient storeAvailabilityClient,
        MvideoPlaywrightReviewSourceService playwrightFallbackService,
        ILogger<MvideoReviewSourceService> logger)
    {
        _apiClient = apiClient;
        _productMetadataClient = productMetadataClient;
        _storeAvailabilityClient = storeAvailabilityClient;
        _playwrightFallbackService = playwrightFallbackService;
        _logger = logger;
    }

    public virtual async Task<ProductReviewSet> GetReviewsByUrlAsync(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            throw new ArgumentException("Некорректная ссылка на товар.");

        if (!uri.Host.Contains("mvideo.ru", StringComparison.OrdinalIgnoreCase))
            throw new KeyNotFoundException("Сейчас поддерживаются только ссылки на М.Видео.");

        var reviewUrl = MvideoUrlHelper.BuildReviewUrl(uri);
        var productId = MvideoUrlHelper.ExtractProductId(uri);
        if (string.IsNullOrWhiteSpace(productId))
            return await _playwrightFallbackService.GetReviewsByUrlAsync(url);

        var apiResult = await _apiClient.GetReviewsByProductIdDetailedAsync(productId);
        var apiReviews = apiResult.ReviewSet;
        if (apiReviews.Reviews.Count == 0)
        {
            try
            {
                return await _playwrightFallbackService.GetReviewsByUrlAsync(url);
            }
            catch (KeyNotFoundException) when (apiResult.IsNotFound)
            {
                throw new KeyNotFoundException("Отзывы для товара М.Видео не найдены ни в BFF API, ни на странице товара.");
            }
        }

        var availability = await TryGetAvailabilityAsync(uri);
        var productImageUrl = await TryGetProductImageUrlAsync(uri);

        return new ProductReviewSet
        {
            ProductName = MvideoUrlHelper.BuildProductNameFromUrl(uri),
            ProductImageUrl = productImageUrl,
            Url = reviewUrl,
            TotalReviewEntries = apiReviews.TotalReviewEntries,
            AvailableStoresCount = availability.AvailableStoresCount,
            Stores = availability.Stores,
            Reviews = apiReviews.Reviews
        };
    }

    private async Task<MvideoStoreAvailabilityClient.MvideoStoreAvailabilityResult> TryGetAvailabilityAsync(Uri uri)
    {
        try
        {
            return await _storeAvailabilityClient.GetAvailabilityAsync(uri);
        }
        catch (Exception exception) when (
            exception is HttpRequestException
            || exception is TaskCanceledException
            || exception is InvalidOperationException)
        {
            _logger.LogWarning(exception, "Не удалось получить наличие по магазинам для M.Video URL {Url}", uri);
            return new MvideoStoreAvailabilityClient.MvideoStoreAvailabilityResult();
        }
    }

    private async Task<string?> TryGetProductImageUrlAsync(Uri uri)
    {
        try
        {
            return await _productMetadataClient.TryGetProductImageUrlAsync(uri);
        }
        catch (Exception exception) when (
            exception is HttpRequestException
            || exception is TaskCanceledException
            || exception is InvalidOperationException)
        {
            _logger.LogWarning(exception, "Не удалось получить изображение товара для M.Video URL {Url}", uri);
            return null;
        }
    }
}
