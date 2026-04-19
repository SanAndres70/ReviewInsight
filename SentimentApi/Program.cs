using System.Text.Json.Serialization;
using SentimentApi.Infrastructure;
using SentimentApi.Options;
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
builder.Services.Configure<SentimentModelOptions>(
    builder.Configuration.GetSection(SentimentModelOptions.SectionName));

// builder.Services.AddScoped<IReviewSourceService, DnsPlaywrightReviewSourceService>();
builder.Services.AddScoped<IReviewSourceService, MvideoPlaywrightReviewSourceService>();

builder.Services.AddSingleton<MlNetReviewSentimentService>();
builder.Services.AddSingleton<OnnxReviewSentimentService>();
builder.Services.AddSingleton<ITextTokenizer, RubertTokenizerService>();
builder.Services.AddSingleton<IAspectDictionaryProvider, JsonAspectDictionaryProvider>();
builder.Services.AddSingleton<IReviewSentimentService>(serviceProvider =>
{
    var options = serviceProvider
        .GetRequiredService<Microsoft.Extensions.Options.IOptions<SentimentModelOptions>>()
        .Value;

    return string.Equals(options.Provider, "Onnx", StringComparison.OrdinalIgnoreCase)
        ? serviceProvider.GetRequiredService<OnnxReviewSentimentService>()
        : serviceProvider.GetRequiredService<MlNetReviewSentimentService>();
});
builder.Services.AddSingleton<IAspectExtractionService, RuleBasedAspectExtractionService>();

builder.Services.AddScoped<IProductAnalysisService, ProductAnalysisService>();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.MapGet("/", () => "ReviewInsight API is running");

app.Services.GetRequiredService<IReviewSentimentService>();

app.Run();
