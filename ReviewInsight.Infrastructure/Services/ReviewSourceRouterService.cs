using ReviewInsight.Application.Services.Interfaces;
using ReviewInsight.Application.Models.Domain;

namespace ReviewInsight.Infrastructure.Services;

public sealed class ReviewSourceRouterService : IReviewSourceService
{
    private readonly MvideoReviewSourceService _mvideoReviewSourceService;
    private readonly EldoradoReviewSourceService _eldoradoReviewSourceService;

    public ReviewSourceRouterService(
        MvideoReviewSourceService mvideoReviewSourceService,
        EldoradoReviewSourceService eldoradoReviewSourceService)
    {
        _mvideoReviewSourceService = mvideoReviewSourceService;
        _eldoradoReviewSourceService = eldoradoReviewSourceService;
    }

    public Task<ProductReviewSet> GetReviewsByUrlAsync(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            throw new ArgumentException("Некорректная ссылка на товар.");

        if (uri.Host.Contains("mvideo.ru", StringComparison.OrdinalIgnoreCase))
            return _mvideoReviewSourceService.GetReviewsByUrlAsync(url);

        if (uri.Host.Contains("eldorado.ru", StringComparison.OrdinalIgnoreCase))
            return _eldoradoReviewSourceService.GetReviewsByUrlAsync(url);

        throw new KeyNotFoundException("Сейчас поддерживаются только ссылки на М.Видео и Эльдорадо.");
    }
}
