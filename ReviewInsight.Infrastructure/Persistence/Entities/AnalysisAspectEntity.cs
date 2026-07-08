namespace ReviewInsight.Infrastructure.Persistence.Entities;

public sealed class AnalysisAspectEntity
{
    public Guid Id { get; set; }
    public Guid AnalysisId { get; set; }
    public string AspectText { get; set; } = string.Empty;
    public string AspectType { get; set; } = string.Empty;
    public int MentionCount { get; set; }
    public int PositiveMentions { get; set; }
    public int NegativeMentions { get; set; }

    public ProductAnalysisHistoryEntity? Analysis { get; set; }
}
