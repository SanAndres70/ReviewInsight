using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReviewInsight.Infrastructure.Persistence;
using SentimentApi.Models.DTO.Auth;

namespace SentimentApi.Tests;

public sealed class AuthControllerIntegrationTests
{
    [Fact]
    public async Task Register_ReturnsTokenAndUserProfile()
    {
        await using var factory = new AuthApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            Email = "user@example.com",
            Password = "StrongPass123",
            DisplayName = "Андрей"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<AuthResponse>();

        Assert.NotNull(payload);
        Assert.False(string.IsNullOrWhiteSpace(payload.AccessToken));
        Assert.Equal("user@example.com", payload.User.Email);
        Assert.Equal("Андрей", payload.User.DisplayName);
        Assert.True(payload.ExpiresAtUtc > DateTime.UtcNow);
    }

    [Fact]
    public async Task Login_Returns401_ForWrongPassword()
    {
        await using var factory = new AuthApplicationFactory();
        using var client = factory.CreateClient();

        await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            Email = "user@example.com",
            Password = "StrongPass123",
            DisplayName = "Андрей"
        });

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = "user@example.com",
            Password = "wrong-pass"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Register_Returns400_ForWeakPassword()
    {
        await using var factory = new AuthApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            Email = "user@example.com",
            Password = "weakpass",
            DisplayName = "Андрей"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_Returns409_ForDuplicateEmail()
    {
        await using var factory = new AuthApplicationFactory();
        using var client = factory.CreateClient();

        var request = new RegisterRequest
        {
            Email = "user@example.com",
            Password = "StrongPass123",
            DisplayName = "Андрей"
        };

        var firstResponse = await client.PostAsJsonAsync("/api/auth/register", request);
        var secondResponse = await client.PostAsJsonAsync("/api/auth/register", request);

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);
    }

    [Fact]
    public async Task Me_ReturnsCurrentUser_ForValidBearerToken()
    {
        await using var factory = new AuthApplicationFactory();
        using var client = factory.CreateClient();

        var registerResponse = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            Email = "user@example.com",
            Password = "StrongPass123",
            DisplayName = "Андрей"
        });

        var authPayload = await registerResponse.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(authPayload);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", authPayload.AccessToken);

        var meResponse = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);

        var profile = await meResponse.Content.ReadFromJsonAsync<UserProfileResponse>();
        Assert.NotNull(profile);
        Assert.Equal(authPayload.User.Id, profile.Id);
        Assert.Equal("user@example.com", profile.Email);
        Assert.Equal("Андрей", profile.DisplayName);
    }

    private sealed class AuthApplicationFactory : WebApplicationFactory<Program>
    {
        private readonly InMemoryDatabaseRoot _databaseRoot = new();
        private readonly string _databaseName = $"auth-tests-{Guid.NewGuid():N}";

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            builder.UseSetting("DisableLocalConfiguration", "true");
            builder.UseSetting("Jwt:SigningKey", "test-signing-key-1234567890-abcdef1234567890");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<ReviewInsightDbContext>>();
                services.RemoveAll<ReviewInsightDbContext>();

                services.AddDbContext<ReviewInsightDbContext>(options =>
                    options.UseInMemoryDatabase(_databaseName, _databaseRoot));
            });
        }
    }
}
