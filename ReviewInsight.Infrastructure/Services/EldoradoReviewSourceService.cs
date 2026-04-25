using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Services.Interfaces;

namespace ReviewInsight.Infrastructure.Services;

public class EldoradoReviewSourceService : IReviewSourceService
{
    public virtual Task<ProductReviewSet> GetReviewsByUrlAsync(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            throw new ArgumentException("Некорректная ссылка на товар.");

        if (!uri.Host.Contains("eldorado.ru", StringComparison.OrdinalIgnoreCase))
            throw new KeyNotFoundException("Сейчас поддерживаются только ссылки на Эльдорадо.");

        throw new HttpRequestException(
            "Эльдорадо сейчас защищает страницы отзывов антибот-проверкой. Прямое получение отзывов временно недоступно.");
    }
}
