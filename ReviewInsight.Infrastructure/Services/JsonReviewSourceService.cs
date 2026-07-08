using System.Text.Json;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Services.Interfaces;

namespace ReviewInsight.Infrastructure.Services;

public class JsonReviewSourceService : IReviewSourceService
{
    public async Task<ProductReviewSet> GetReviewsByUrlAsync(string url)
    {
        var filePath = Path.Combine(AppContext.BaseDirectory, "Data", "sample-url-map.json");

        if (!File.Exists(filePath))
            throw new FileNotFoundException("Файл sample-url-map.json не найден.", filePath);

        var json = await File.ReadAllTextAsync(filePath);

        var items = JsonSerializer.Deserialize<List<ProductReviewSet>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (items is null || items.Count == 0)
            throw new InvalidOperationException("Не удалось прочитать данные отзывов.");

        var match = items.FirstOrDefault(x => x.Url.Equals(url, StringComparison.OrdinalIgnoreCase));

        if (match is null)
            throw new KeyNotFoundException("Для указанной ссылки отзывы не найдены.");

        return match;
    }
}