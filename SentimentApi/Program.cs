using System.Text.Json.Serialization;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using ReviewInsight.Application.DependencyInjection;
using ReviewInsight.Infrastructure.DependencyInjection;
using ReviewInsight.Infrastructure.Options;
using ReviewInsight.Infrastructure.Persistence;
using SentimentApi.Infrastructure;
using SentimentApi.Models.DTO;
using SentimentApi.Options;


var builder = WebApplication.CreateBuilder(args);
var disableLocalConfiguration = builder.Configuration.GetValue<bool>("DisableLocalConfiguration");
if (!disableLocalConfiguration)
    builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SupportNonNullableReferenceTypes();
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT access token"
    });
    options.OperationFilter<AuthorizeOperationFilter>();
});
builder.Services.Configure<ClientUiOptions>(
    builder.Configuration.GetSection(ClientUiOptions.SectionName));
builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);

var jwtOptions = JwtOptionsResolver.Build(builder.Configuration);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.MapGet("/", () => "ReviewInsight API is running");
app.MapGet("/demo", () => Results.Redirect("/demo/index.html"))
    .ExcludeFromDescription();
app.MapGet(
    "/api/client-config",
    (Microsoft.Extensions.Options.IOptions<ClientUiOptions> options) =>
    {
        var ui = options.Value;

        return Results.Ok(new ClientConfigResponse
        {
            YandexMapsApiKey = ui.YandexMapsApiKey,
            HasYandexMapsApiKey = !string.IsNullOrWhiteSpace(ui.YandexMapsApiKey),
            MaxStoresOnMap = Math.Max(1, ui.MaxStoresOnMap)
        });
    })
    .WithName("GetClientConfig")
    .WithSummary("Возвращает конфигурацию demo-клиента.")
    .Produces<ClientConfigResponse>(StatusCodes.Status200OK);

app.Services.GetRequiredService<ReviewInsight.Application.Services.Interfaces.IReviewSentimentService>();

using (var scope = app.Services.CreateScope())
{
    var databaseOptions = scope.ServiceProvider
        .GetRequiredService<Microsoft.Extensions.Options.IOptions<DatabaseOptions>>()
        .Value;

    if (databaseOptions.ApplyMigrationsOnStartup)
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<ReviewInsightDbContext>();
        if (dbContext.Database.IsRelational())
            dbContext.Database.Migrate();
    }

    if (databaseOptions.SeedDemoData)
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<ReviewInsightDbContext>();
        await ReviewInsightDemoDataSeeder.SeedAsync(dbContext);
    }
}

app.Run();

public partial class Program;
