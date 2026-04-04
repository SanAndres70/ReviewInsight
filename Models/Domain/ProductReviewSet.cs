namespace SentimentApi.Models.Domain;
public class ProductReviewSet
{
    public string ProductName { get; set; } = "";
    public string Url { get; set; } = "";
    public List<Review> Reviews { get; set; } = new();
}