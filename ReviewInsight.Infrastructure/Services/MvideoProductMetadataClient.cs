using System.Net;
using System.Text.RegularExpressions;

namespace ReviewInsight.Infrastructure.Services;

public sealed class MvideoProductMetadataClient
{
    private static readonly Regex MetaContentRegex = new(
        "<meta[^>]+(?:property|name)=[\"'](?<name>[^\"']+)[\"'][^>]+content=[\"'](?<content>[^\"']+)[\"'][^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly HttpClient _httpClient;

    public MvideoProductMetadataClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<string?> TryGetProductImageUrlAsync(Uri productUri)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, MvideoUrlHelper.NormalizeProductUrl(productUri));
        request.Headers.TryAddWithoutValidation(
            "User-Agent",
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36");

        using var response = await _httpClient.SendAsync(request);
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            return null;

        response.EnsureSuccessStatusCode();

        var html = await response.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(html))
            return null;

        return ExtractMetaContent(html, "og:image")
               ?? ExtractMetaContent(html, "twitter:image")
               ?? ExtractMetaContent(html, "vk:image");
    }

    private static string? ExtractMetaContent(string html, string metaName)
    {
        foreach (Match match in MetaContentRegex.Matches(html))
        {
            if (!string.Equals(match.Groups["name"].Value.Trim(), metaName, StringComparison.OrdinalIgnoreCase))
                continue;

            var content = WebUtility.HtmlDecode(match.Groups["content"].Value.Trim());
            return string.IsNullOrWhiteSpace(content) ? null : content;
        }

        return null;
    }
}
