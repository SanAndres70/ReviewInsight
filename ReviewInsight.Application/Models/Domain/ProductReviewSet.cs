namespace ReviewInsight.Application.Models.Domain;
public class ProductReviewSet
{
    public string ProductName { get; set; } = "";
    public string? ProductImageUrl { get; set; }
    public string Url { get; set; } = "";
    public int TotalReviewEntries { get; set; }
    public int AvailableStoresCount { get; set; }
    public List<StoreAvailability> Stores { get; set; } = new();
    public List<Review> Reviews { get; set; } = new();
}
