using SentimentApi.Models.Domain;
using SentimentApi.Models.DTO;
using SentimentApi.Models.ML;

namespace SentimentApi.Mappers;

public static class ReviewMapper
{
    public static AnalyzedReview ToDto(Review review, string sentiment)
    {
        return new AnalyzedReview
        {
            Text = review.Text,
            Sentiment = sentiment == "Positive"
            ? SentimentLabel.Positive
            : SentimentLabel.Negative
        };
    }
}