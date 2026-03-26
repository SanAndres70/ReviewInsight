namespace SentimentApi.Models;

public class ProductReviewsFile
{
    public string ProductName { get; set; } = "";
    public List<string> Reviews { get; set; } = new();
}