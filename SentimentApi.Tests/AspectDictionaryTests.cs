using System.Text.Json;

namespace SentimentApi.Tests;

public sealed class AspectDictionaryTests
{
    [Fact]
    public void Dictionary_DoesNotContainKnownNoisyAliases()
    {
        var aliases = LoadAliases();

        Assert.DoesNotContain("видео", aliases);
        Assert.DoesNotContain("быстро", aliases);
        Assert.DoesNotContain("быстрый", aliases);
        Assert.DoesNotContain("режим", aliases);
        Assert.DoesNotContain("ловит", aliases);
        Assert.DoesNotContain("прием", aliases);
        Assert.DoesNotContain("модем", aliases);
        Assert.DoesNotContain("4g", aliases);
        Assert.DoesNotContain("3g", aliases);
        Assert.DoesNotContain("usb", aliases);
        Assert.DoesNotContain("zte", aliases);
        Assert.DoesNotContain("huawei", aliases);
        Assert.DoesNotContain("digma", aliases);
        Assert.DoesNotContain("внешне", aliases);
        Assert.DoesNotContain("без нареканий", aliases);
        Assert.DoesNotContain("работает исправно", aliases);
        Assert.DoesNotContain("мощный", aliases);
        Assert.DoesNotContain("удобно", aliases);
        Assert.DoesNotContain("комфорт", aliases);
        Assert.DoesNotContain("стильно", aliases);
        Assert.DoesNotContain("красивый", aliases);
        Assert.DoesNotContain("симпатичный", aliases);
        Assert.DoesNotContain("материалы", aliases);
        Assert.DoesNotContain("температура", aliases);
        Assert.DoesNotContain("горячий", aliases);
        Assert.DoesNotContain("установка", aliases);
        Assert.DoesNotContain("подключение", aliases);
        Assert.DoesNotContain("настроить", aliases);
        Assert.DoesNotContain("настроил", aliases);
        Assert.DoesNotContain("стоимость", aliases);
        Assert.DoesNotContain("размер", aliases);
        Assert.DoesNotContain("большой", aliases);
        Assert.DoesNotContain("маленький", aliases);
        Assert.DoesNotContain("возможности", aliases);
        Assert.DoesNotContain("опции", aliases);
        Assert.DoesNotContain("режимы", aliases);
        Assert.DoesNotContain("объем", aliases);
        Assert.DoesNotContain("объём", aliases);
        Assert.DoesNotContain("просторный", aliases);
        Assert.DoesNotContain("снимки", aliases);
        Assert.DoesNotContain("фотографии", aliases);
        Assert.DoesNotContain("фото", aliases);
    }

    [Fact]
    public void Dictionary_ContainsUniversalProductAspects()
    {
        var entries = LoadEntries();

        Assert.Contains(entries, entry => entry.Name == "батарея");
        Assert.Contains(entries, entry => entry.Name == "экран");
        Assert.Contains(entries, entry => entry.Name == "цена");
        Assert.Contains(entries, entry => entry.Name == "настройка");
        Assert.Contains(entries, entry => entry.Name == "размер");
        Assert.Contains(entries, entry => entry.Name == "вместительность");
    }

    private static HashSet<string> LoadAliases()
    {
        return LoadEntries()
            .SelectMany(entry => entry.Aliases)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static List<AspectDictionaryEntryFile> LoadEntries()
    {
        var filePath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "..",
            "SentimentApi",
            "Data",
            "aspect-dictionary.json"));

        var json = File.ReadAllText(filePath);

        return JsonSerializer.Deserialize<List<AspectDictionaryEntryFile>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? [];
    }

    private sealed class AspectDictionaryEntryFile
    {
        public string Name { get; set; } = string.Empty;
        public List<string> Aliases { get; set; } = [];
    }
}
