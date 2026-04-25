using ReviewInsight.Application.Models.Domain;

namespace ReviewInsight.Application.Services.Interfaces;

public interface IReviewSourceService
{
    Task<ProductReviewSet> GetReviewsByUrlAsync(string url);
}