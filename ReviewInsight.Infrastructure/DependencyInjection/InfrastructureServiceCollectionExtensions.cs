using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using ReviewInsight.Infrastructure.Services.Interfaces;
using ReviewInsight.Infrastructure.Options;
using ReviewInsight.Infrastructure.Persistence;
using ReviewInsight.Infrastructure.Services;
using ReviewInsight.Application.Services;
using ReviewInsight.Application.Services.Interfaces;

namespace ReviewInsight.Infrastructure.DependencyInjection;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("REVIEWINSIGHT_DB_CONNECTION")
            ?? configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Connection string 'DefaultConnection' was not found for infrastructure services.");

        services.AddDbContext<ReviewInsightDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.Configure<SentimentModelOptions>(
            configuration.GetSection(SentimentModelOptions.SectionName));
        services.Configure<SummaryGenerationOptions>(
            configuration.GetSection(SummaryGenerationOptions.SectionName));
        services.Configure<DatabaseOptions>(
            configuration.GetSection(DatabaseOptions.SectionName));
        services.Configure<MvideoStoreAvailabilityOptions>(
            configuration.GetSection(MvideoStoreAvailabilityOptions.SectionName));
        services.Configure<MvideoReviewDebugOptions>(
            configuration.GetSection(MvideoReviewDebugOptions.SectionName));
        services.Configure<JwtOptions>(
            configuration.GetSection(JwtOptions.SectionName));
        services.PostConfigure<JwtOptions>(options =>
        {
            var signingKey = Environment.GetEnvironmentVariable("REVIEWINSIGHT_JWT_SIGNING_KEY");
            if (!string.IsNullOrWhiteSpace(signingKey))
                options.SigningKey = signingKey;
        });

        services.AddHttpClient<MvideoReviewsApiClient>();
        services.AddHttpClient<MvideoProductMetadataClient>();
        services.AddHttpClient<OllamaSummaryGenerationService>();

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IProductAnalysisPersistence, ProductAnalysisPersistenceRepository>();
        services.AddScoped<MvideoStoreAvailabilityClient>();
        services.AddScoped<MvideoReviewSourceService>();
        services.AddScoped<MvideoPlaywrightReviewSourceService>();
        services.AddScoped<EldoradoReviewSourceService>();
        services.AddScoped<ReviewSourceRouterService>();
        services.AddScoped<IReviewSourceService>(serviceProvider =>
            serviceProvider.GetRequiredService<ReviewSourceRouterService>());

        services.AddSingleton<IPasswordHashService, PasswordHashService>();
        services.AddSingleton<IProductUrlNormalizer, ProductUrlNormalizerService>();
        services.AddSingleton<IAspectDictionaryProvider, JsonAspectDictionaryProvider>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<ITextTokenizer, RubertTokenizerService>();
        services.AddSingleton<MlNetReviewSentimentService>();
        services.AddSingleton<OnnxReviewSentimentService>();
        services.AddSingleton<IReviewSentimentService>(serviceProvider =>
        {
            var options = serviceProvider
                .GetRequiredService<IOptions<SentimentModelOptions>>()
                .Value;

            return string.Equals(options.Provider, "Onnx", StringComparison.OrdinalIgnoreCase)
                ? serviceProvider.GetRequiredService<OnnxReviewSentimentService>()
                : serviceProvider.GetRequiredService<MlNetReviewSentimentService>();
        });

        services.AddScoped<ISummaryGenerationService>(serviceProvider =>
        {
            var options = serviceProvider
                .GetRequiredService<IOptions<SummaryGenerationOptions>>()
                .Value;

            return string.Equals(options.Provider, "LocalLlm", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(options.Provider, "Ollama", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(options.Provider, "DeepSeek", StringComparison.OrdinalIgnoreCase)
                ? serviceProvider.GetRequiredService<OllamaSummaryGenerationService>()
                : serviceProvider.GetRequiredService<RuleBasedSummaryGenerationService>();
        });

        return services;
    }
}
