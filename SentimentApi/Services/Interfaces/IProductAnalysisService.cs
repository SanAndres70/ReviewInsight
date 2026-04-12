using SentimentApi.Models.Domain;

namespace SentimentApi.Services.Interfaces;

public interface IProductAnalysisService
{
    Task<ProductAnalysisReport> AnalyzeByUrlAsync(ProductAnalysisRequest request);
}