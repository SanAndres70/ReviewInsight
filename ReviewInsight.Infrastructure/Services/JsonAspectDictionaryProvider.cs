using System.Text.Json;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Services.Interfaces;

namespace ReviewInsight.Infrastructure.Services;

public sealed class JsonAspectDictionaryProvider : IAspectDictionaryProvider
{
    private readonly IReadOnlyList<AspectDictionaryEntry> _entries;

    public JsonAspectDictionaryProvider()
    {
        var filePath = Path.Combine(AppContext.BaseDirectory, "Data", "aspect-dictionary.json");

        if (!File.Exists(filePath))
            throw new FileNotFoundException("Файл aspect-dictionary.json не найден.", filePath);

        var json = File.ReadAllText(filePath);
        var entries = JsonSerializer.Deserialize<List<AspectDictionaryEntry>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (entries is null || entries.Count == 0)
            throw new InvalidOperationException("Не удалось прочитать словарь аспектов.");

        _entries = entries
            .Where(entry => !string.IsNullOrWhiteSpace(entry.Name) && entry.Aliases.Count > 0)
            .Select(entry => new AspectDictionaryEntry
            {
                Name = entry.Name.Trim(),
                Aliases = entry.Aliases
                    .Where(alias => !string.IsNullOrWhiteSpace(alias))
                    .Select(alias => alias.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList()
            })
            .ToList();

        if (_entries.Count == 0)
            throw new InvalidOperationException("Словарь аспектов пуст после валидации.");
    }

    public IReadOnlyList<AspectDictionaryEntry> GetAll()
    {
        return _entries;
    }
}
