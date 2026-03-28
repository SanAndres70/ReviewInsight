using SentimentApi.Models;

namespace SentimentApi.Services.Interfaces;

public interface IReviewSourceService
{
    Task<ProductReviewSet> GetReviewsByUrlAsync(string url);
}