using System.Text.Json.Serialization;
using SentimentApi.Models.Domain;
using SentimentApi.Models.DTO;
using SentimentApi.Models.ML;
using SentimentApi.Services;
using SentimentApi.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<IReviewSourceService, JsonReviewSourceService>();
builder.Services.AddSingleton<IReviewSentimentService, MlNetReviewSentimentService>();
builder.Services.AddSingleton<IAspectExtractionService, RuleBasedAspectExtractionService>();
builder.Services.AddSingleton<IProductAnalysisService, ProductAnalysisService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapGet("/", () => "ReviewInsight API is running");

app.MapPost("/api/product/analyze-by-url", async (AnalyzeProductByUrlRequest request, IProductAnalysisService productAnalysisService) =>
{
    if (request is null || string.IsNullOrWhiteSpace(request.Url))
    {
        return Results.BadRequest(new { message = "Необходимо передать ссылку на товар." });
    }

    try
    {
        var result = await productAnalysisService.AnalyzeByUrlAsync(request.Url.Trim());
        return Results.Ok(result);
    }
    catch (KeyNotFoundException ex)
    {
        return Results.NotFound(new { message = ex.Message });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

app.MapGet("/api/model/info", (IReviewSentimentService sentimentService) =>
{
    if (sentimentService is MlNetReviewSentimentService mlService)
    {
        return Results.Ok(new
        {
            message = "Модель инициализирована",
            trainingItemsCount = mlService.TrainingItemsCount
        });
    }

    return Results.Ok(new { message = "Сервис sentiment analysis зарегистрирован" });
});

app.Run();