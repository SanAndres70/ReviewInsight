using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ReviewInsight.Application.Options;
using ReviewInsight.Application.Services;
using ReviewInsight.Application.Services.Interfaces;

namespace ReviewInsight.Application.DependencyInjection;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddMemoryCache();
        services.Configure<AnalysisCacheOptions>(
            configuration.GetSection(AnalysisCacheOptions.SectionName));

        services.AddScoped<IAuthService, AuthService>();
        services.AddSingleton<IAspectExtractionService, RuleBasedAspectExtractionService>();
        services.AddSingleton<RuleBasedSummaryGenerationService>();
        services.AddScoped<IProductAnalysisService, ProductAnalysisService>();

        return services;
    }
}
