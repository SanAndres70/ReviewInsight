using ReviewInsight.Infrastructure.Models.ONNX;

namespace ReviewInsight.Infrastructure.Services.Interfaces;

public interface ITextTokenizer
{
    OnnxTokenizationResult Tokenize(string text, int maxSequenceLength);
}
