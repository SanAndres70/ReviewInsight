namespace ReviewInsight.Application.Options;

public sealed class AnalysisCacheOptions
{
    public const string SectionName = "AnalysisCache";

    public bool Enabled { get; set; } = true;
    public int AbsoluteExpirationMinutes { get; set; } = 30;
    public string CacheKeyVersion { get; set; } = "v1";
}
