using SentimentApi.Models.ONNX;

namespace SentimentApi.Services.Interfaces;

public interface ITextTokenizer
{
    OnnxTokenizationResult Tokenize(string text, int maxSequenceLength);
}
