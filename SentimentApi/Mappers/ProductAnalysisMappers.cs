using ReviewInsight.Application.Models.Domain;
using SentimentApi.Models.DTO;

namespace SentimentApi.Mappers;

public static class ProductAnalysisMapper
{
    public static ProductAnalysisRequest ToDomain(AnalyzeProductByUrlRequest dto)
    {
        return new ProductAnalysisRequest
        {
            Url = dto.Url,
            ForceRefresh = dto.ForceRefresh
        };
    }

    public static AnalyzeProductByUrlRequest ToDto(ProductAnalysisRequest domain)
    {
        return new AnalyzeProductByUrlRequest
        {
            Url = domain.Url,
            ForceRefresh = domain.ForceRefresh
        };
    }

    public static ProductAnalysisResult ToDto(ProductAnalysisReport domain)
    {
        return new ProductAnalysisResult
        {
            ProductName = domain.ProductName,
            ProductImageUrl = domain.ProductImageUrl,
            Url = domain.Url,
            TotalReviews = domain.TotalReviews,
            ProcessedReviewsCount = domain.ProcessedReviewsCount,
            PositiveCount = domain.PositiveCount,
            NegativeCount = domain.NegativeCount,
            UncertainCount = domain.UncertainCount,
            SentimentScore = domain.SentimentScore,
            Pros = domain.AspectSummary.Pros,
            Cons = domain.AspectSummary.Cons,
            Controversial = domain.AspectSummary.Controversial,
            AspectInsights = domain.AspectSummary.Insights
                .Select(ProductAspectInsightMapper.ToDto)
                .ToList(),
            Summary = domain.Summary,
            SummarySource = domain.SummarySource,
            CacheStatus = domain.CacheStatus,
            AvailableStoresCount = domain.AvailableStoresCount,
            Stores = domain.Stores.Select(StoreAvailabilityMapper.ToDto).ToList(),
            Reviews = domain.Reviews.Select(ReviewMapper.ToDto).ToList()
        };
    }

    public static ProductAnalysisReport ToDomain(ProductAnalysisResult dto)
    {
        return new ProductAnalysisReport
        {
            ProductName = dto.ProductName,
            ProductImageUrl = dto.ProductImageUrl,
            Url = dto.Url,
            TotalReviews = dto.TotalReviews,
            ProcessedReviewsCount = dto.ProcessedReviewsCount,
            PositiveCount = dto.PositiveCount,
            NegativeCount = dto.NegativeCount,
            UncertainCount = dto.UncertainCount,
            SentimentScore = dto.SentimentScore,
            Summary = dto.Summary,
            SummarySource = dto.SummarySource,
            CacheStatus = dto.CacheStatus,
            AvailableStoresCount = dto.AvailableStoresCount,
            Stores = dto.Stores.Select(StoreAvailabilityMapper.ToDomain).ToList(),
            AspectSummary = new ProductAspectSummary
            {
                Pros = dto.Pros,
                Cons = dto.Cons,
                Controversial = dto.Controversial,
                Insights = dto.AspectInsights
                    .Select(ProductAspectInsightMapper.ToDomain)
                    .ToList()
            },
            Reviews = dto.Reviews.Select(ReviewMapper.ToDomain).ToList()
        };
    }
}
