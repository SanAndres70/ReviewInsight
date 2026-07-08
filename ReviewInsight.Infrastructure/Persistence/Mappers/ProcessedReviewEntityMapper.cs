using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Models.ML;
using ReviewInsight.Infrastructure.Persistence.Entities;

namespace ReviewInsight.Infrastructure.Persistence.Mappers;

internal static class ProcessedReviewEntityMapper
{
    public static IReadOnlyCollection<ProcessedReviewEntity> ToEntities(
        Guid analysisId,
        IEnumerable<ReviewAnalysis> reviews,
        DateTime createdAtUtc)
    {
        return reviews
            .Select((review, index) => ToEntity(review, analysisId, index + 1, createdAtUtc))
            .ToList();
    }

    public static ProcessedReviewEntity ToEntity(
        ReviewAnalysis review,
        Guid analysisId,
        int sortOrder,
        DateTime createdAtUtc)
    {
        return new ProcessedReviewEntity
        {
            Id = Guid.NewGuid(),
            AnalysisId = analysisId,
            SortOrder = sortOrder,
            Text = review.Text,
            Sentiment = review.Sentiment.ToString(),
            SentimentScore = review.Probability,
            CreatedAtUtc = createdAtUtc
        };
    }

    public static ReviewAnalysis ToDomain(ProcessedReviewEntity entity)
    {
        return new ReviewAnalysis
        {
            Text = entity.Text,
            Sentiment = ParseSentiment(entity.Sentiment),
            Probability = (float)entity.SentimentScore
        };
    }

    private static SentimentLabel ParseSentiment(string sentiment)
    {
        return Enum.TryParse<SentimentLabel>(sentiment, ignoreCase: true, out var parsed)
            ? parsed
            : SentimentLabel.Uncertain;
    }
}
