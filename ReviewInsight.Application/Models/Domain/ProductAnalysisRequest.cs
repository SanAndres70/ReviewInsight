namespace ReviewInsight.Application.Models.Domain;

public class ProductAnalysisRequest
{
    public string Url { get; set; } = "";
    public bool ForceRefresh { get; set; }
    public Guid? UserId { get; set; }
}
