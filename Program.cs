using System.Text.Json.Serialization;
using SentimentApi.Infrastructure;
using SentimentApi.Services;
using SentimentApi.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<IReviewSourceService, JsonReviewSourceService>();
builder.Services.AddSingleton<IReviewSentimentService, MlNetReviewSentimentService>();
builder.Services.AddSingleton<IAspectExtractionService, RuleBasedAspectExtractionService>();
builder.Services.AddSingleton<IProductAnalysisService, ProductAnalysisService>();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();

app.MapGet("/", () => Results.Ok(new
{
    message = "ReviewInsight API is running"
}));

app.Run();