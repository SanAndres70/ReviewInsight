namespace SentimentModelTrainer.Models;

public sealed class ExportMetadata
{
    public string ModelId { get; set; } = string.Empty;
    public int MaxSequenceLength { get; set; }
    public Dictionary<string, string> Labels { get; set; } = new();
    public List<string> InputNames { get; set; } = new();
}
