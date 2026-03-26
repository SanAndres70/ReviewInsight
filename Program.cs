using SentimentApi.Models;
using SentimentApi.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<SentimentModelService>();
builder.Services.AddSingleton<ProductReviewAnalyzer>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapGet("/", () => "Sentiment API is running");

app.MapGet("/api/model/info", (SentimentModelService modelService) =>
{
    return Results.Ok(new
    {
        message = "Модель инициализирована",
        trainingItemsCount = modelService.TrainingItemsCount
    });
});

app.MapPost("/api/products/analyze", (ProductReviewsFile input, ProductReviewAnalyzer analyzer) =>
{
    if (input is null)
    {
        return Results.BadRequest(new { message = "Тело запроса пустое" });
    }

    if (string.IsNullOrWhiteSpace(input.ProductName))
    {
        return Results.BadRequest(new { message = "Не указано название товара" });
    }

    if (input.Reviews is null || input.Reviews.Count == 0)
    {
        return Results.BadRequest(new { message = "Список отзывов пуст" });
    }

    var cleanedReviews = input.Reviews
        .Where(r => !string.IsNullOrWhiteSpace(r))
        .Select(r => r.Trim())
        .ToList();

    if (cleanedReviews.Count == 0)
    {
        return Results.BadRequest(new { message = "Все отзывы пустые" });
    }

    var normalizedInput = new ProductReviewsFile
    {
        ProductName = input.ProductName.Trim(),
        Reviews = cleanedReviews
    };

    var result = analyzer.Analyze(normalizedInput);

    return Results.Ok(result);
});

app.Run();