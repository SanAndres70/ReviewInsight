using SentimentApi.Models.DTO;
using SentimentApi.Models.Domain;

namespace SentimentApi.Services.Interfaces;

public interface IAspectExtractionService
{
    ProductAspectSummary Extract(IEnumerable<ReviewAnalysis> reviews);
}