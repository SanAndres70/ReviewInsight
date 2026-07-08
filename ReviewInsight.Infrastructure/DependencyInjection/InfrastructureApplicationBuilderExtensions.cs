using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using ReviewInsight.Application.Services.Interfaces;
using ReviewInsight.Infrastructure.Options;
using ReviewInsight.Infrastructure.Persistence;

namespace ReviewInsight.Infrastructure.DependencyInjection;

public static class InfrastructureApplicationBuilderExtensions
{
    public static async Task InitializeInfrastructureAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var serviceProvider = scope.ServiceProvider;
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("InfrastructureStartup");

        _ = serviceProvider.GetRequiredService<IReviewSentimentService>();

        var databaseOptions = serviceProvider
            .GetRequiredService<IOptions<DatabaseOptions>>()
            .Value;

        if (!databaseOptions.ApplyMigrationsOnStartup && !databaseOptions.SeedDemoData)
            return;

        try
        {
            var dbContext = serviceProvider.GetRequiredService<ReviewInsightDbContext>();

            if (databaseOptions.ApplyMigrationsOnStartup && dbContext.Database.IsRelational())
                await dbContext.Database.MigrateAsync(cancellationToken);

            if (databaseOptions.SeedDemoData)
                await ReviewInsightDemoDataSeeder.SeedAsync(dbContext);
        }
        catch (NpgsqlException exception)
        {
            logger.LogWarning(
                exception,
                "Skipping database startup tasks because PostgreSQL is unavailable. " +
                "Start PostgreSQL or disable Database:ApplyMigrationsOnStartup and Database:SeedDemoData.");
        }
    }
}
