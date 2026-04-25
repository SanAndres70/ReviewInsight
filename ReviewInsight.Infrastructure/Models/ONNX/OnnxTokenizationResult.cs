namespace ReviewInsight.Infrastructure.Models.ONNX;

public sealed class OnnxTokenizationResult
{
    public long[] InputIds { get; init; } = [];
    public long[] AttentionMask { get; init; } = [];
    public long[]? TokenTypeIds { get; init; }
}
