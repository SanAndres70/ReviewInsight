using ReviewInsight.Infrastructure.Options;

namespace SentimentApi.Infrastructure;

internal static class JwtOptionsResolver
{
    public static JwtOptions Build(IConfiguration configuration)
    {
        var options = configuration
            .GetSection(JwtOptions.SectionName)
            .Get<JwtOptions>() ?? new JwtOptions();

        var signingKey = Environment.GetEnvironmentVariable("REVIEWINSIGHT_JWT_SIGNING_KEY");
        if (!string.IsNullOrWhiteSpace(signingKey))
            options.SigningKey = signingKey;

        if (string.IsNullOrWhiteSpace(options.SigningKey)
            || options.SigningKey.StartsWith("__SET_", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "JWT signing key is not configured. Set Jwt:SigningKey or REVIEWINSIGHT_JWT_SIGNING_KEY.");
        }

        return options;
    }
}
