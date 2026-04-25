using ReviewInsight.Application.Models.Domain;
using SentimentApi.Models.DTO;

namespace SentimentApi.Mappers;

public static class ProductAspectInsightMapper
{
    public static ProductAspectInsightDto ToDto(ProductAspectInsight domain)
    {
        return new ProductAspectInsightDto
        {
            Aspect = domain.Aspect,
            PositiveMentions = domain.PositiveMentions,
            NegativeMentions = domain.NegativeMentions,
            TotalMentions = domain.TotalMentions,
            PositiveShare = domain.PositiveShare,
            NegativeShare = domain.NegativeShare,
            DominantSentiment = domain.DominantSentiment,
            PositiveExamples = domain.PositiveExamples,
            NegativeExamples = domain.NegativeExamples
        };
    }

    public static ProductAspectInsight ToDomain(ProductAspectInsightDto dto)
    {
        return new ProductAspectInsight
        {
            Aspect = dto.Aspect,
            PositiveMentions = dto.PositiveMentions,
            NegativeMentions = dto.NegativeMentions,
            TotalMentions = dto.TotalMentions,
            PositiveShare = dto.PositiveShare,
            NegativeShare = dto.NegativeShare,
            DominantSentiment = dto.DominantSentiment,
            PositiveExamples = dto.PositiveExamples,
            NegativeExamples = dto.NegativeExamples
        };
    }
}
