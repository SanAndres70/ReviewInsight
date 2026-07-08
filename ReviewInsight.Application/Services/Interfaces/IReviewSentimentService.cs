using ReviewInsight.Application.Models.Domain;

namespace ReviewInsight.Application.Services.Interfaces;

public interface IReviewSentimentService
{
    ReviewAnalysis Analyze(string reviewText);
}