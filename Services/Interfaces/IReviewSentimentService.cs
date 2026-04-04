using SentimentApi.Models.DTO;

namespace SentimentApi.Services.Interfaces;

public interface IReviewSentimentService
{
    AnalyzedReview Analyze(string reviewText);
}