namespace ReviewInsight.Infrastructure.Options;

public sealed class SentimentModelOptions
{
    public const string SectionName = "SentimentModel";

    public string Provider { get; set; } = "MlNet";
    public string OnnxModelPath { get; set; } = "Data/OnnxSentiment/model.onnx";
    public string OnnxMetadataPath { get; set; } = "Data/OnnxSentiment/model-info.json";
    public string TokenizerPath { get; set; } = "Data/OnnxSentiment";
    public int MaxSequenceLength { get; set; } = 128;
}
