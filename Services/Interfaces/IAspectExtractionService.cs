using SentimentApi.Models;

namespace SentimentApi.Services.Interfaces;

public interface IAspectExtractionService
{
    ProductAspectSummary Extract(IEnumerable<AnalyzedReview> reviews);
}