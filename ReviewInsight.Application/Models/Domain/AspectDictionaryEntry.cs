namespace ReviewInsight.Application.Models.Domain;

public class AspectDictionaryEntry
{
    public string Name { get; set; } = "";
    public List<string> Aliases { get; set; } = new();
}
