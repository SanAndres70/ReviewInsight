using ReviewInsight.Application.Models.Domain;
using SentimentApi.Models.DTO;

namespace SentimentApi.Mappers;

public static class ProductAnalysisHistoryMapper
{
    public static ProductAnalysisHistoryItemDto ToDto(ProductAnalysisHistoryEntry domain)
    {
        return new ProductAnalysisHistoryItemDto
        {
            Id = domain.Id,
            NormalizedUrl = domain.NormalizedUrl,
            ProductName = domain.ProductName,
            ProductUrl = domain.ProductUrl,
            Summary = domain.Summary,
            SummarySource = domain.SummarySource,
            SentimentScore = domain.SentimentScore,
            TotalReviews = domain.TotalReviews,
            ProcessedReviewsCount = domain.ProcessedReviewsCount,
            PositiveCount = domain.PositiveCount,
            NegativeCount = domain.NegativeCount,
            UncertainCount = domain.UncertainCount,
            AvailableStoresCount = domain.AvailableStoresCount,
            CreatedAtUtc = domain.CreatedAtUtc
        };
    }
}
