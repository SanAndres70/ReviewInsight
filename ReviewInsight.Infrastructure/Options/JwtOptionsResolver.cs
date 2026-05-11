using Microsoft.Extensions.Configuration;

namespace ReviewInsight.Infrastructure.Options;

public static class JwtOptionsResolver
{
    public static JwtOptions Build(IConfiguration configuration)
    {
        var options = configuration
            .GetSection(JwtOptions.SectionName)
            .Get<JwtOptions>() ?? new JwtOptions();

        ApplyEnvironmentOverrides(options);

        if (string.IsNullOrWhiteSpace(options.SigningKey)
            || options.SigningKey.StartsWith("__SET_", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "JWT signing key is not configured. Set Jwt:SigningKey or REVIEWINSIGHT_JWT_SIGNING_KEY.");
        }

        return options;
    }

    public static void ApplyEnvironmentOverrides(JwtOptions options)
    {
        var signingKey = Environment.GetEnvironmentVariable("REVIEWINSIGHT_JWT_SIGNING_KEY");
        if (!string.IsNullOrWhiteSpace(signingKey))
            options.SigningKey = signingKey;
    }
}
