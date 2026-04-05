using System.Text.Json.Serialization;
using SentimentApi.Services;
using SentimentApi.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddControllers();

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

app.MapControllers(); 

app.MapGet("/", () => "ReviewInsight API is running");

app.Run();