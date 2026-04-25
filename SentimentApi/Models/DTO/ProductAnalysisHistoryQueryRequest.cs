namespace SentimentApi.Models.DTO;

public sealed class ProductAnalysisHistoryQueryRequest
{
    public string? ProductName { get; set; }
    public string? SortBy { get; set; }
    public bool Descending { get; set; } = true;
    public int Skip { get; set; }
    public int Take { get; set; } = 20;
}
