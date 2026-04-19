using System.Text;
using System.Text.RegularExpressions;
using SentimentApi.Models.Domain;
using SentimentApi.Models.ML;
using SentimentApi.Services.Interfaces;

namespace SentimentApi.Services;

public class RuleBasedAspectExtractionService : IAspectExtractionService
{
    private readonly IReadOnlyList<AspectMatcher> _aspects;

    public RuleBasedAspectExtractionService(IAspectDictionaryProvider aspectDictionaryProvider)
    {
        _aspects = aspectDictionaryProvider
            .GetAll()
            .Select(entry => new AspectMatcher(
                entry.Name,
                entry.Aliases
                    .Select(BuildAliasPattern)
                    .DistinctBy(pattern => pattern.ToString())
                    .ToList()))
            .ToList();
    }

    public ProductAspectSummary Extract(IEnumerable<ReviewAnalysis> reviews)
    {
        var positiveMentions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var negativeMentions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var positiveExamples = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var negativeExamples = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var aspect in _aspects)
        {
            positiveMentions[aspect.Name] = 0;
            negativeMentions[aspect.Name] = 0;
            positiveExamples[aspect.Name] = new List<string>();
            negativeExamples[aspect.Name] = new List<string>();
        }

        foreach (var review in reviews)
        {
            var text = NormalizeText(review.Text);
            var sections = ParseSections(text);

            foreach (var aspect in _aspects)
            {
                var matchedPositive = TryExtractSectionSnippet(sections.Pros, aspect.Patterns, out var positiveSnippet);
                var negativeSnippet = string.Empty;
                var matchedNegative = HasMeaningfulCons(sections.Cons)
                    && TryExtractSectionSnippet(sections.Cons, aspect.Patterns, out negativeSnippet);

                if (matchedPositive)
                {
                    positiveMentions[aspect.Name]++;
                    AddExample(positiveExamples[aspect.Name], positiveSnippet);
                }

                if (matchedNegative)
                {
                    negativeMentions[aspect.Name]++;
                    AddExample(negativeExamples[aspect.Name], negativeSnippet);
                }

                if (matchedPositive || matchedNegative)
                    continue;

                if (!TryExtractSectionSnippet(sections.Comment, aspect.Patterns, out var commentSnippet))
                    continue;

                if (review.Sentiment == SentimentLabel.Positive)
                {
                    positiveMentions[aspect.Name]++;
                    AddExample(positiveExamples[aspect.Name], commentSnippet);
                }

                if (review.Sentiment == SentimentLabel.Negative)
                {
                    negativeMentions[aspect.Name]++;
                    AddExample(negativeExamples[aspect.Name], commentSnippet);
                }
            }
        }

        var pros = new List<string>();
        var cons = new List<string>();
        var controversial = new List<string>();
        var insights = new List<ProductAspectInsight>();

        foreach (var aspect in _aspects)
        {
            var pos = positiveMentions[aspect.Name];
            var neg = negativeMentions[aspect.Name];
            var total = pos + neg;

            if (pos > 0 && neg == 0)
                pros.Add(aspect.Name);
            else if (neg > 0 && pos == 0)
                cons.Add(aspect.Name);
            else if (pos > 0 && neg > 0)
                controversial.Add(aspect.Name);

            if (total == 0)
                continue;

            var positiveShare = Math.Round((double)pos / total * 100, 2);
            var negativeShare = Math.Round((double)neg / total * 100, 2);

            insights.Add(new ProductAspectInsight
            {
                Aspect = aspect.Name,
                PositiveMentions = pos,
                NegativeMentions = neg,
                TotalMentions = total,
                PositiveShare = positiveShare,
                NegativeShare = negativeShare,
                DominantSentiment = pos > neg
                    ? "Positive"
                    : pos < neg
                        ? "Negative"
                        : "Mixed",
                PositiveExamples = positiveExamples[aspect.Name],
                NegativeExamples = negativeExamples[aspect.Name]
            });
        }

        return new ProductAspectSummary
        {
            Pros = pros,
            Cons = cons,
            Controversial = controversial,
            Insights = insights
                .OrderByDescending(i => i.TotalMentions)
                .ThenBy(i => i.Aspect, StringComparer.OrdinalIgnoreCase)
                .ToList()
        };
    }

    private static bool TryExtractSectionSnippet(string? text, IEnumerable<Regex> patterns, out string snippet)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            snippet = string.Empty;
            return false;
        }

        foreach (var pattern in patterns)
        {
            var match = pattern.Match(text);
            if (!match.Success)
                continue;

            snippet = BuildSnippet(text, match.Index, match.Length);
            return true;
        }

        snippet = string.Empty;
        return false;
    }

    private static Regex BuildAliasPattern(string alias)
    {
        var normalizedAlias = NormalizeText(alias);
        var escaped = Regex.Escape(normalizedAlias);
        var flexibleWhitespacePattern = Regex.Replace(escaped, @"\\ ", @"\s+");
        var pattern = $@"(?<![\p{{L}}\p{{Nd}}]){flexibleWhitespacePattern}(?![\p{{L}}\p{{Nd}}])";

        return new Regex(pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    }

    private static string NormalizeText(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormC);
        var builder = new StringBuilder(normalized.Length);

        foreach (var character in normalized)
            builder.Append(char.IsWhiteSpace(character) ? ' ' : character);

        return Regex.Replace(builder.ToString(), @"\s+", " ").Trim();
    }

    private static string BuildSnippet(string text, int matchIndex, int matchLength)
    {
        var sentenceSnippet = TryBuildSentenceSnippet(text, matchIndex, matchLength);
        if (!string.IsNullOrWhiteSpace(sentenceSnippet))
            return sentenceSnippet;

        if (text.Length <= 180)
            return text.Trim();

        const int leftContext = 70;
        const int rightContext = 110;

        var start = Math.Max(0, matchIndex - leftContext);
        var end = Math.Min(text.Length, matchIndex + matchLength + rightContext);

        if (start > 0)
        {
            while (start < matchIndex && !char.IsWhiteSpace(text[start]))
                start++;
        }

        if (end < text.Length)
        {
            while (end > matchIndex + matchLength && !char.IsWhiteSpace(text[end - 1]))
                end--;
        }

        var snippet = text[start..end].Trim();

        if (start > 0)
            snippet = "... " + snippet;

        if (end < text.Length)
            snippet += " ...";

        return snippet;
    }

    private static string TryBuildSentenceSnippet(string text, int matchIndex, int matchLength)
    {
        const int maxSnippetLength = 160;

        var leftBoundary = FindLeftBoundary(text, matchIndex);
        var rightBoundary = FindRightBoundary(text, matchIndex + matchLength);

        var snippet = text[leftBoundary..rightBoundary].Trim(' ', '.', ',', ';', ':');
        if (string.IsNullOrWhiteSpace(snippet))
            return string.Empty;

        if (snippet.Length > maxSnippetLength)
            snippet = TrimToNearestWord(snippet, maxSnippetLength) + " ...";

        return snippet.Trim();
    }

    private static int FindLeftBoundary(string text, int index)
    {
        for (var i = index - 1; i >= 0; i--)
        {
            if (IsSentenceBoundary(text[i]))
                return i + 1;
        }

        return 0;
    }

    private static int FindRightBoundary(string text, int index)
    {
        for (var i = index; i < text.Length; i++)
        {
            if (IsSentenceBoundary(text[i]))
                return i;
        }

        return text.Length;
    }

    private static bool IsSentenceBoundary(char character)
    {
        return character is '.' or '!' or '?' or ';';
    }

    private static string TrimToNearestWord(string text, int maxLength)
    {
        if (text.Length <= maxLength)
            return text;

        var candidate = text[..maxLength];
        var lastWhitespace = candidate.LastIndexOf(' ');

        if (lastWhitespace <= 0)
            return candidate.Trim();

        return candidate[..lastWhitespace].Trim();
    }

    private static void AddExample(List<string> examples, string snippet)
    {
        if (examples.Count >= 3)
            return;

        if (examples.Contains(snippet, StringComparer.OrdinalIgnoreCase))
            return;

        examples.Add(snippet);
    }

    private static ReviewSections ParseSections(string text)
    {
        var pros = ExtractSection(text, "Плюсы", "Минусы", "Комментарий");
        var cons = ExtractSection(text, "Минусы", "Комментарий");
        var comment = ExtractSection(text, "Комментарий");

        if (string.IsNullOrWhiteSpace(comment))
            comment = text;

        return new ReviewSections(pros, cons, comment);
    }

    private static string ExtractSection(string text, string sectionName, params string[] nextSections)
    {
        var nextPattern = nextSections.Length == 0
            ? "$"
            : string.Join("|", nextSections.Select(Regex.Escape));

        var pattern = $@"(?:^|\s){Regex.Escape(sectionName)}\s+(.*?)(?=\s+(?:{nextPattern})\s+|$)";
        var match = Regex.Match(
            text,
            pattern,
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);

        return match.Success ? match.Groups[1].Value.Trim() : string.Empty;
    }

    private static bool HasMeaningfulCons(string consSection)
    {
        if (string.IsNullOrWhiteSpace(consSection))
            return false;

        var normalized = consSection.Trim().Trim('.', ',', ';', ':', '-', ' ');

        return !normalized.Equals("нет", StringComparison.OrdinalIgnoreCase)
               && !normalized.Equals("не обнаружил", StringComparison.OrdinalIgnoreCase)
               && !normalized.Equals("не обнаружено", StringComparison.OrdinalIgnoreCase)
               && !normalized.Equals("никаких", StringComparison.OrdinalIgnoreCase)
               && !normalized.Equals("никаких претензий", StringComparison.OrdinalIgnoreCase);
    }

    private sealed record AspectMatcher(string Name, IReadOnlyList<Regex> Patterns);
    private sealed record ReviewSections(string Pros, string Cons, string Comment);
}
