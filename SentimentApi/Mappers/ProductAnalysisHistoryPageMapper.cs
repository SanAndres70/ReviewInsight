using ReviewInsight.Application.Models.Domain;
using SentimentApi.Models.DTO;

namespace SentimentApi.Mappers;

public static class ProductAnalysisHistoryPageMapper
{
    public static ProductAnalysisHistoryPageDto ToDto(ProductAnalysisHistoryPage domain)
    {
        return new ProductAnalysisHistoryPageDto
        {
            ProductNameQuery = domain.ProductNameQuery,
            SortBy = domain.SortBy,
            Descending = domain.Descending,
            Skip = domain.Skip,
            Take = domain.Take,
            TotalCount = domain.TotalCount,
            Items = domain.Items.Select(ProductAnalysisHistoryMapper.ToDto).ToList()
        };
    }
}
