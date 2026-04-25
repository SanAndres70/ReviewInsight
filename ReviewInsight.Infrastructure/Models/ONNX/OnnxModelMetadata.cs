namespace ReviewInsight.Infrastructure.Models.ONNX;

public sealed class OnnxModelMetadata
{
    public string ModelId { get; set; } = string.Empty;
    public DateTime DownloadedAt { get; set; }
    public string OnnxPath { get; set; } = string.Empty;
    public string TokenizerPath { get; set; } = string.Empty;
    public Dictionary<string, string> Labels { get; set; } = new();
    public List<string> InputNames { get; set; } = new();
    public int MaxSequenceLength { get; set; }
}
