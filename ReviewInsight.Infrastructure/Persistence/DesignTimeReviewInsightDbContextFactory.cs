using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace ReviewInsight.Infrastructure.Persistence;

public sealed class DesignTimeReviewInsightDbContextFactory : IDesignTimeDbContextFactory<ReviewInsightDbContext>
{
    public ReviewInsightDbContext CreateDbContext(string[] args)
    {
        var environmentName =
            Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? "Development";

        var configuration = new ConfigurationBuilder()
            .SetBasePath(ResolveContentRoot())
            .AddJsonFile("SentimentApi/appsettings.json", optional: false)
            .AddJsonFile($"SentimentApi/appsettings.{environmentName}.json", optional: true)
            .AddJsonFile("SentimentApi/appsettings.Local.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString =
            Environment.GetEnvironmentVariable("REVIEWINSIGHT_DB_CONNECTION")
            ?? configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Connection string 'DefaultConnection' was not found for design-time DbContext creation.");

        var builder = new DbContextOptionsBuilder<ReviewInsightDbContext>();
        builder.UseNpgsql(connectionString);

        return new ReviewInsightDbContext(builder.Options);
    }

    private static string ResolveContentRoot()
    {
        var currentDirectory = Directory.GetCurrentDirectory();
        if (Directory.Exists(Path.Combine(currentDirectory, "SentimentApi")))
            return currentDirectory;

        var assemblyDirectory = AppContext.BaseDirectory;
        var candidate = Path.GetFullPath(Path.Combine(assemblyDirectory, "..", "..", "..", ".."));

        return Directory.Exists(Path.Combine(candidate, "SentimentApi"))
            ? candidate
            : currentDirectory;
    }
}
