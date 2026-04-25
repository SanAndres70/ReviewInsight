using System.Net.Http.Json;
using System.Net;
using System.Text.Json.Serialization;
using ReviewInsight.Application.Models.Domain;

namespace ReviewInsight.Infrastructure.Services;

public class MvideoReviewsApiClient
{
    private const int ReviewsPerPage = 20;
    private const int MaxReviewsToAnalyze = 100;

    private readonly HttpClient _httpClient;

    public MvideoReviewsApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<ProductReviewSet> GetReviewsByProductIdAsync(string productId)
    {
        return (await GetReviewsByProductIdDetailedAsync(productId)).ReviewSet;
    }

    public async Task<MvideoReviewsApiFetchResult> GetReviewsByProductIdDetailedAsync(string productId)
    {
        var result = new List<Review>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var currentPage = 1;
        var totalPages = 1;
        var totalReviewEntries = 0;
        HttpStatusCode? lastStatusCode = null;

        while (currentPage <= totalPages && result.Count < MaxReviewsToAnalyze)
        {
            var endpoint = BuildEndpoint(productId, currentPage);

            using var response = await _httpClient.GetAsync(endpoint);
            lastStatusCode = response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode == HttpStatusCode.NotFound)
                    break;

                if (response.StatusCode == HttpStatusCode.Forbidden
                    || response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    throw new HttpRequestException(
                        $"M.Video BFF заблокировал доступ к отзывам. HTTP {(int)response.StatusCode}.",
                        null,
                        response.StatusCode);
                }

                if ((int)response.StatusCode >= 500)
                {
                    throw new HttpRequestException(
                        $"M.Video BFF недоступен. HTTP {(int)response.StatusCode}.",
                        null,
                        response.StatusCode);
                }

                if (currentPage > 1 && result.Count > 0)
                    break;

                throw new HttpRequestException(
                    $"M.Video BFF вернул неожиданный ответ. HTTP {(int)response.StatusCode}.",
                    null,
                    response.StatusCode);
            }

            var payload = await response.Content.ReadFromJsonAsync<MvideoReviewsApiResponse>();
            var body = payload?.Body;
            var reviews = body?.Reviews ?? [];
            totalReviewEntries = Math.Max(totalReviewEntries, body?.Meta?.TotalCount ?? body?.TotalNumber ?? 0);

            if (reviews.Count == 0 && currentPage == 1)
                break;

            foreach (var review in reviews)
            {
                var text = BuildReviewText(review);
                if (string.IsNullOrWhiteSpace(text) || !seen.Add(text))
                    continue;

                result.Add(new Review
                {
                    Text = text,
                    Source = "mvideo"
                });

                if (result.Count >= MaxReviewsToAnalyze)
                    break;
            }

            totalPages = Math.Max(body?.Meta?.TotalPages ?? 1, 1);
            currentPage++;
        }

        return new MvideoReviewsApiFetchResult
        {
            StatusCode = lastStatusCode,
            ReviewSet = new ProductReviewSet
            {
                TotalReviewEntries = totalReviewEntries,
                Reviews = result
            }
        };
    }

    internal static string BuildReviewText(MvideoApiReview review)
    {
        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(review.Benefits))
            parts.Add($"Плюсы {NormalizeApiText(review.Benefits)}");

        if (!string.IsNullOrWhiteSpace(review.Drawbacks))
            parts.Add($"Минусы {NormalizeApiText(review.Drawbacks)}");

        if (!string.IsNullOrWhiteSpace(review.Text))
            parts.Add($"Комментарий {NormalizeApiText(review.Text)}");

        return string.Join(" ", parts).Trim();
    }

    private static string BuildEndpoint(string productId, int page)
    {
        return
            $"https://www.mvideo.ru/bff/reviews/aplaut?context=product&contextId={productId}&filter=&sort=helpfulness%3Adesc&page={page}&perPage={ReviewsPerPage}";
    }

    private static string NormalizeApiText(string text)
    {
        var normalized = text
            .Replace("&quot;", "\"", StringComparison.Ordinal)
            .Replace("<br>", " ", StringComparison.OrdinalIgnoreCase)
            .Replace("<br/>", " ", StringComparison.OrdinalIgnoreCase)
            .Replace("<br />", " ", StringComparison.OrdinalIgnoreCase);

        return CleanText(normalized);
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

    internal sealed class MvideoReviewsApiResponse
    {
        [JsonPropertyName("body")]
        public MvideoReviewsApiBody? Body { get; set; }
    }

    internal sealed class MvideoReviewsApiBody
    {
        [JsonPropertyName("totalNumber")]
        public int TotalNumber { get; set; }

        [JsonPropertyName("meta")]
        public MvideoReviewsApiMeta? Meta { get; set; }

        [JsonPropertyName("reviews")]
        public List<MvideoApiReview> Reviews { get; set; } = [];
    }

    internal sealed class MvideoReviewsApiMeta
    {
        [JsonPropertyName("totalCount")]
        public int TotalCount { get; set; }

        [JsonPropertyName("totalPages")]
        public int TotalPages { get; set; }
    }

    internal sealed class MvideoApiReview
    {
        [JsonPropertyName("text")]
        public string Text { get; set; } = string.Empty;

        [JsonPropertyName("drawbacks")]
        public string Drawbacks { get; set; } = string.Empty;

        [JsonPropertyName("benefits")]
        public string Benefits { get; set; } = string.Empty;
    }

    public sealed class MvideoReviewsApiFetchResult
    {
        public HttpStatusCode? StatusCode { get; init; }
        public ProductReviewSet ReviewSet { get; init; } = new();
        public bool IsNotFound => StatusCode == HttpStatusCode.NotFound;
    }
}
