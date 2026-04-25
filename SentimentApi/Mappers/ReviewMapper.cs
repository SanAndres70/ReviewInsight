using ReviewInsight.Application.Models.Domain;
using SentimentApi.Models.DTO;

namespace SentimentApi.Mappers;

public static class ReviewMapper
{
    public static AnalyzedReviewDto ToDto(ReviewAnalysis review)
    {
        return new AnalyzedReviewDto
        {
            Text = review.Text,
            Sentiment = review.Sentiment,
            Probability = review.Probability
        };
    }

    public static ReviewAnalysis ToDomain(AnalyzedReviewDto dto)
    {
        return new ReviewAnalysis
        {
            Text = dto.Text,
            Sentiment = dto.Sentiment,
            Probability = dto.Probability
        };
    }
}