namespace ReviewInsight.Infrastructure.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "ReviewInsight";
    public string Audience { get; set; } = "ReviewInsight.Client";
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenLifetimeMinutes { get; set; } = 120;
}
