namespace ReviewInsight.Application.Models.Domain;
public class Review
{
    public string Text { get; set; } = "";
    public int? Rating { get; set; }
    public DateTime? PublishedAt { get; set; }
    public string Source { get; set; } = "";
}