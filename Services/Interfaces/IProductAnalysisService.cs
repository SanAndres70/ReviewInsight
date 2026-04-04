using SentimentApi.Models.DTO;

namespace SentimentApi.Services.Interfaces;

public interface IProductAnalysisService
{
    Task<ProductAnalysisResult> AnalyzeByUrlAsync(string url);
}