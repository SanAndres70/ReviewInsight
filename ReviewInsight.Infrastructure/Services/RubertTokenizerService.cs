using ReviewInsight.Infrastructure.Models.ONNX;
using ReviewInsight.Infrastructure.Options;
using ReviewInsight.Infrastructure.Services.Interfaces;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace ReviewInsight.Infrastructure.Services;

public sealed class RubertTokenizerService : ITextTokenizer
{
    private readonly string _tokenizerPath;
    private readonly Dictionary<string, int> _vocabulary;
    private readonly TokenizerConfig _config;
    private readonly SpecialTokensMap _specialTokens;
    private readonly int _unkTokenId;
    private readonly int _clsTokenId;
    private readonly int _sepTokenId;
    private readonly int _padTokenId;

    public RubertTokenizerService(IOptions<SentimentModelOptions> options)
    {
        var settings = options.Value;
        _tokenizerPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, settings.TokenizerPath));

        if (!Directory.Exists(_tokenizerPath))
            throw new FileNotFoundException("Директория tokenizer не найдена.", _tokenizerPath);

        _config = LoadTokenizerConfig();
        _specialTokens = LoadSpecialTokensMap();
        _vocabulary = LoadVocabulary();

        _unkTokenId = GetRequiredTokenId(_specialTokens.UnkToken);
        _clsTokenId = GetRequiredTokenId(_specialTokens.ClsToken);
        _sepTokenId = GetRequiredTokenId(_specialTokens.SepToken);
        _padTokenId = GetRequiredTokenId(_specialTokens.PadToken);
    }

    public OnnxTokenizationResult Tokenize(string text, int maxSequenceLength)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Текст для токенизации пуст.");

        if (maxSequenceLength < 2)
            throw new ArgumentOutOfRangeException(nameof(maxSequenceLength), "maxSequenceLength должен быть не меньше 2.");

        var basicTokens = BasicTokenize(text);
        var wordPieceTokens = new List<string>();

        foreach (var token in basicTokens)
            wordPieceTokens.AddRange(TokenizeWordPiece(token));

        var maxContentLength = maxSequenceLength - 2;
        if (wordPieceTokens.Count > maxContentLength)
            wordPieceTokens = wordPieceTokens.Take(maxContentLength).ToList();

        var tokens = new List<string>(wordPieceTokens.Count + 2)
        {
            _specialTokens.ClsToken
        };
        tokens.AddRange(wordPieceTokens);
        tokens.Add(_specialTokens.SepToken);

        var inputIds = new long[maxSequenceLength];
        var attentionMask = new long[maxSequenceLength];
        var tokenTypeIds = new long[maxSequenceLength];

        for (var i = 0; i < maxSequenceLength; i++)
            inputIds[i] = _padTokenId;

        for (var i = 0; i < tokens.Count; i++)
        {
            inputIds[i] = TryGetTokenId(tokens[i], out var tokenId) ? tokenId : _unkTokenId;
            attentionMask[i] = 1;
            tokenTypeIds[i] = 0;
        }

        return new OnnxTokenizationResult
        {
            InputIds = inputIds,
            AttentionMask = attentionMask,
            TokenTypeIds = tokenTypeIds
        };
    }

    private TokenizerConfig LoadTokenizerConfig()
    {
        var path = Path.Combine(_tokenizerPath, "tokenizer_config.json");
        if (!File.Exists(path))
            return new TokenizerConfig();

        var json = File.ReadAllText(path);
        var config = JsonSerializer.Deserialize<TokenizerConfig>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        return config ?? new TokenizerConfig();
    }

    private SpecialTokensMap LoadSpecialTokensMap()
    {
        var path = Path.Combine(_tokenizerPath, "special_tokens_map.json");
        if (!File.Exists(path))
            return new SpecialTokensMap();

        var json = File.ReadAllText(path);
        var map = JsonSerializer.Deserialize<SpecialTokensMap>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        return map ?? new SpecialTokensMap();
    }

    private Dictionary<string, int> LoadVocabulary()
    {
        var vocabPath = Path.Combine(_tokenizerPath, "vocab.txt");
        if (!File.Exists(vocabPath))
            throw new FileNotFoundException("Файл vocab.txt не найден.", vocabPath);

        var vocabulary = new Dictionary<string, int>(StringComparer.Ordinal);
        var lines = File.ReadAllLines(vocabPath);

        for (var index = 0; index < lines.Length; index++)
        {
            var token = lines[index].TrimEnd('\r', '\n');
            if (string.IsNullOrEmpty(token))
                continue;

            vocabulary[token] = index;
        }

        return vocabulary;
    }

    private List<string> BasicTokenize(string text)
    {
        var cleaned = CleanText(text);
        if (_config.TokenizeChineseChars)
            cleaned = TokenizeChineseChars(cleaned);

        var originalTokens = WhitespaceTokenize(cleaned);
        var splitTokens = new List<string>();

        foreach (var token in originalTokens)
        {
            if (string.IsNullOrWhiteSpace(token))
                continue;

            var normalized = token;

            if (_config.DoLowerCase)
                normalized = normalized.ToLowerInvariant();

            if (ShouldStripAccents())
                normalized = StripAccents(normalized);

            splitTokens.AddRange(SplitOnPunctuation(normalized));
        }

        return splitTokens.Where(token => !string.IsNullOrWhiteSpace(token)).ToList();
    }

    private List<string> TokenizeWordPiece(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return [];

        const int maxInputCharsPerWord = 100;
        if (token.Length > maxInputCharsPerWord)
            return [_specialTokens.UnkToken];

        var subTokens = new List<string>();
        var start = 0;

        while (start < token.Length)
        {
            var end = token.Length;
            string? currentSubToken = null;

            while (start < end)
            {
                var piece = token[start..end];
                if (start > 0)
                    piece = "##" + piece;

                if (_vocabulary.ContainsKey(piece))
                {
                    currentSubToken = piece;
                    break;
                }

                end--;
            }

            if (currentSubToken is null)
                return [_specialTokens.UnkToken];

            subTokens.Add(currentSubToken);
            start = end;
        }

        return subTokens;
    }

    private static string CleanText(string text)
    {
        var builder = new StringBuilder(text.Length);

        foreach (var character in text)
        {
            if (character == '\0' || IsControl(character))
                continue;

            builder.Append(IsWhitespace(character) ? ' ' : character);
        }

        return builder.ToString();
    }

    private static IEnumerable<string> WhitespaceTokenize(string text)
    {
        return text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    private static string TokenizeChineseChars(string text)
    {
        var builder = new StringBuilder(text.Length * 2);

        foreach (var character in text)
        {
            if (IsChineseChar(character))
            {
                builder.Append(' ');
                builder.Append(character);
                builder.Append(' ');
            }
            else
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    private static IEnumerable<string> SplitOnPunctuation(string token)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();

        foreach (var character in token)
        {
            if (IsPunctuation(character))
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }

                tokens.Add(character.ToString());
            }
            else
            {
                current.Append(character);
            }
        }

        if (current.Length > 0)
            tokens.Add(current.ToString());

        return tokens;
    }

    private bool ShouldStripAccents()
    {
        return _config.StripAccents ?? _config.DoLowerCase;
    }

    private static string StripAccents(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);

        foreach (var character in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(character);
            if (category != UnicodeCategory.NonSpacingMark)
                builder.Append(character);
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    private int GetRequiredTokenId(string token)
    {
        if (!_vocabulary.TryGetValue(token, out var tokenId))
            throw new InvalidOperationException($"Токен '{token}' не найден в vocab.txt.");

        return tokenId;
    }

    private bool TryGetTokenId(string token, out int tokenId)
    {
        return _vocabulary.TryGetValue(token, out tokenId);
    }

    private static bool IsWhitespace(char character)
    {
        return character is ' ' or '\t' or '\n' or '\r' || char.IsWhiteSpace(character);
    }

    private static bool IsControl(char character)
    {
        if (character is '\t' or '\n' or '\r')
            return false;

        return char.IsControl(character);
    }

    private static bool IsPunctuation(char character)
    {
        var category = CharUnicodeInfo.GetUnicodeCategory(character);

        return category is UnicodeCategory.ConnectorPunctuation
            or UnicodeCategory.DashPunctuation
            or UnicodeCategory.OpenPunctuation
            or UnicodeCategory.ClosePunctuation
            or UnicodeCategory.InitialQuotePunctuation
            or UnicodeCategory.FinalQuotePunctuation
            or UnicodeCategory.OtherPunctuation
            or UnicodeCategory.MathSymbol
            or UnicodeCategory.CurrencySymbol
            or UnicodeCategory.ModifierSymbol
            or UnicodeCategory.OtherSymbol;
    }

    private static bool IsChineseChar(char character)
    {
        var codePoint = (int)character;

        return codePoint is >= 0x4E00 and <= 0x9FFF
            or >= 0x3400 and <= 0x4DBF
            or >= 0x20000 and <= 0x2A6DF
            or >= 0x2A700 and <= 0x2B73F
            or >= 0x2B740 and <= 0x2B81F
            or >= 0x2B820 and <= 0x2CEAF
            or >= 0xF900 and <= 0xFAFF
            or >= 0x2F800 and <= 0x2FA1F;
    }

    private sealed class TokenizerConfig
    {
        public bool DoLowerCase { get; set; }
        public bool DoBasicTokenize { get; set; } = true;
        public bool TokenizeChineseChars { get; set; } = true;
        public bool? StripAccents { get; set; }
    }

    private sealed class SpecialTokensMap
    {
        public string UnkToken { get; set; } = "[UNK]";
        public string SepToken { get; set; } = "[SEP]";
        public string PadToken { get; set; } = "[PAD]";
        public string ClsToken { get; set; } = "[CLS]";
        public string MaskToken { get; set; } = "[MASK]";
    }
}
