namespace SentimentApi.Models.DTO;
public class AnalyzeProductByUrlRequest
{
    public required string Url { get; set; }
    public bool ForceRefresh { get; set; }
}
