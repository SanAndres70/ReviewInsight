using SentimentApi.Models;

namespace SentimentApi.Services.Interfaces;

public interface IReviewSentimentService
{
    AnalyzedReview Analyze(string reviewText);
}