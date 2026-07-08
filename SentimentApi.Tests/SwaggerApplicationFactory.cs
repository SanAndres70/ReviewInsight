using Microsoft.AspNetCore.Mvc.Testing;

namespace SentimentApi.Tests;

public sealed class SwaggerApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.UseSetting("DisableLocalConfiguration", "true");
        builder.UseSetting("Jwt:SigningKey", "test-signing-key-1234567890-abcdef1234567890");
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Database=test;Username=test;Password=test");
        builder.UseSetting("Database:ApplyMigrationsOnStartup", "false");
        builder.UseSetting("Database:SeedDemoData", "false");
    }
}
