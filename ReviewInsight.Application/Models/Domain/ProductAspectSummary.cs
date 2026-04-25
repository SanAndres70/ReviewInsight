namespace ReviewInsight.Application.Models.Domain;

public class ProductAspectSummary
{
    public List<string> Pros { get; set; } = new();
    public List<string> Cons { get; set; } = new();
    public List<string> Controversial { get; set; } = new();
    public List<ProductAspectInsight> Insights { get; set; } = new();
}
