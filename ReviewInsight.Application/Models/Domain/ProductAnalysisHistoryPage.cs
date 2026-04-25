namespace ReviewInsight.Application.Models.Domain;

public sealed class ProductAnalysisHistoryPage
{
    public string ProductNameQuery { get; set; } = string.Empty;
    public string SortBy { get; set; } = "createdAtUtc";
    public bool Descending { get; set; } = true;
    public int Skip { get; set; }
    public int Take { get; set; }
    public int TotalCount { get; set; }
    public List<ProductAnalysisHistoryEntry> Items { get; set; } = [];
}
