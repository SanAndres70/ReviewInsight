using SentimentApi.Models.Domain;

namespace SentimentApi.Services.Interfaces;

public interface IReviewSentimentService
{
    ReviewAnalysis Analyze(string reviewText);
}