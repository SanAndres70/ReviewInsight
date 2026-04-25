using ReviewInsight.Application.Models.Domain;

namespace ReviewInsight.Application.Services.Interfaces;

public interface IAspectExtractionService
{
    ProductAspectSummary Extract(IEnumerable<ReviewAnalysis> reviews);
}
