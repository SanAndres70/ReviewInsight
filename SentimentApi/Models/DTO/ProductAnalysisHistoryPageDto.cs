namespace SentimentApi.Models.DTO;

public sealed class ProductAnalysisHistoryPageDto
{
    public required string ProductNameQuery { get; set; }
    public required string SortBy { get; set; }
    public bool Descending { get; set; }
    public int Skip { get; set; }
    public int Take { get; set; }
    public int TotalCount { get; set; }
    public required List<ProductAnalysisHistoryItemDto> Items { get; set; }
}
