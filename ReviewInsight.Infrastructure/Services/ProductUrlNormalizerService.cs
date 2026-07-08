using ReviewInsight.Application.Services.Interfaces;

namespace ReviewInsight.Infrastructure.Services;

public sealed class ProductUrlNormalizerService : IProductUrlNormalizer
{
    public string Normalize(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return url.Trim();

        return uri.Host.Contains("mvideo.ru", StringComparison.OrdinalIgnoreCase)
            ? MvideoUrlHelper.NormalizeProductUrl(uri)
            : uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
    }
}
