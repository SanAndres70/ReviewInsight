using System.Text.RegularExpressions;
using System.Globalization;

namespace ReviewInsight.Infrastructure.Services;

public static class MvideoUrlHelper
{
    private static readonly Dictionary<string, string> CategoryTranslations = new(StringComparer.OrdinalIgnoreCase)
    {
        ["holodilnik"] = "Холодильник",
        ["smartfon"] = "Смартфон",
        ["naushniki"] = "Наушники",
        ["pylesos"] = "Пылесос",
        ["televizor"] = "Телевизор",
        ["monitor"] = "Монитор",
        ["noutbuk"] = "Ноутбук",
        ["planshet"] = "Планшет",
        ["stiralnaya"] = "Стиральная",
        ["mashina"] = "машина",
        ["kholodilnik"] = "Холодильник"
    };

    private static readonly Dictionary<string, string> TokenTranslations = new(StringComparer.OrdinalIgnoreCase)
    {
        ["mnogodvernyi"] = "многодверный",
        ["besprovodnaya"] = "беспроводная",
        ["besprovodnoi"] = "беспроводной",
        ["besprovodnye"] = "беспроводные",
        ["akustika"] = "акустика",
        ["vnutrikanalnye"] = "внутриканальные",
        ["bluetooth"] = "Bluetooth"
    };

    public static string NormalizeProductUrl(Uri uri)
    {
        var normalizedPath = Regex.Replace(
            uri.AbsolutePath,
            @"/reviews/?$",
            "",
            RegexOptions.IgnoreCase);

        if (string.IsNullOrWhiteSpace(normalizedPath))
            normalizedPath = "/";

        normalizedPath = normalizedPath.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(normalizedPath))
            normalizedPath = "/";

        return $"{uri.Scheme.ToLowerInvariant()}://{uri.Host.ToLowerInvariant()}{normalizedPath.ToLowerInvariant()}";
    }

    public static string BuildReviewUrl(Uri uri)
    {
        var url = NormalizeProductUrl(uri);

        if (url.Contains("/reviews", StringComparison.OrdinalIgnoreCase))
            return url;

        return url.TrimEnd('/') + "/reviews";
    }

    public static string ExtractProductId(Uri uri)
    {
        var match = Regex.Match(uri.AbsolutePath, @"-(\d+)(?:/reviews)?/?$", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : string.Empty;
    }

    public static string BuildProductNameFromUrl(Uri uri)
    {
        var normalizedPath = Regex.Replace(
            uri.AbsolutePath,
            @"/reviews/?$",
            "",
            RegexOptions.IgnoreCase);

        var segment = normalizedPath
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(part => part.Contains('-', StringComparison.Ordinal));

        if (string.IsNullOrWhiteSpace(segment))
            return "Товар М.Видео";

        var withoutId = Regex.Replace(segment, @"-\d+(?:/reviews)?$", string.Empty);
        var decoded = Uri.UnescapeDataString(withoutId).Trim();

        return string.IsNullOrWhiteSpace(decoded)
            ? "Товар М.Видео"
            : FormatProductSlugName(decoded);
    }

    public static string CleanProductName(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var cleaned = CleanText(text);

        cleaned = Regex.Replace(
            cleaned,
            @"^Отзывы\s+о\s+товаре\s+",
            "",
            RegexOptions.IgnoreCase);

        cleaned = Regex.Replace(
            cleaned,
            @"\s*[-|]\s*М\.?Видео.*$",
            "",
            RegexOptions.IgnoreCase);

        cleaned = Regex.Replace(
            cleaned,
            @"\s*[-|]\s*отзывы.*$",
            "",
            RegexOptions.IgnoreCase);

        cleaned = Regex.Replace(
            cleaned,
            @"\s*[-|]\s*Отзывы.*$",
            "",
            RegexOptions.IgnoreCase);

        cleaned = cleaned.Trim();

        if (string.Equals(cleaned, "Отзывы", StringComparison.OrdinalIgnoreCase))
            return string.Empty;

        return cleaned;
    }

    private static string CleanText(string text)
    {
        return string.Join(
            " ",
            text
                .Replace("\n", " ")
                .Replace("\r", " ")
                .Replace("\t", " ")
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        ).Trim();
    }

    private static string FormatProductSlugName(string slug)
    {
        var parts = slug
            .Split('-', StringSplitOptions.RemoveEmptyEntries)
            .ToList();

        if (parts.Count == 0)
            return "Товар М.Видео";

        if (parts.Count >= 2
            && CategoryTranslations.ContainsKey(parts[0])
            && string.Equals(parts[0], "stiralnaya", StringComparison.OrdinalIgnoreCase)
            && string.Equals(parts[1], "mashina", StringComparison.OrdinalIgnoreCase))
        {
            parts[0] = "Стиральная машина";
            parts.RemoveAt(1);
        }
        else if (CategoryTranslations.TryGetValue(parts[0], out var translatedCategory))
        {
            parts[0] = translatedCategory;
        }

        var formattedParts = parts
            .Select((part, index) => FormatProductToken(part, index == 0))
            .Where(part => !string.IsNullOrWhiteSpace(part))
            .ToList();

        return formattedParts.Count == 0
            ? "Товар М.Видео"
            : string.Join(" ", formattedParts);
    }

    private static string FormatProductToken(string token, bool isFirstToken)
    {
        if (string.IsNullOrWhiteSpace(token))
            return string.Empty;

        if (ContainsCyrillic(token))
            return token;

        if (TokenTranslations.TryGetValue(token, out var translatedToken))
            return isFirstToken ? CapitalizeFirstLetter(translatedToken) : translatedToken;

        if (Regex.IsMatch(token, @"\d", RegexOptions.CultureInvariant))
            return token.ToUpperInvariant();

        if (token.Length <= 3)
            return token.ToUpperInvariant();

        if (isFirstToken && CategoryTranslations.ContainsValue(token))
            return token;

        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(token.ToLowerInvariant());
    }

    private static string CapitalizeFirstLetter(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        if (value.Length == 1)
            return value.ToUpperInvariant();

        return char.ToUpperInvariant(value[0]) + value[1..];
    }

    private static bool ContainsCyrillic(string value)
    {
        return value.Any(character => character is >= '\u0400' and <= '\u04FF');
    }
}
