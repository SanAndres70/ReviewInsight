using System.Text;
using System.Text.RegularExpressions;
using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Models.ML;
using ReviewInsight.Application.Services.Interfaces;

namespace ReviewInsight.Application.Services;

public class RuleBasedAspectExtractionService : IAspectExtractionService
{
    private static readonly string[] RussianInflectionEndings =
    [
        "иями", "ями", "ами", "иях", "ях", "ах", "ия", "ья", "ей", "ой", "ий", "ый", "ая", "яя", "ое", "ее",
        "ам", "ям", "ом", "ем", "ов", "ев", "ы", "и", "а", "я", "у", "ю", "е", "о", "ь"
    ];

    private static readonly HashSet<string> EmptyConsMarkers = new(StringComparer.OrdinalIgnoreCase)
    {
        "нет",
        "нет недостатков",
        "недостатков нет",
        "минусов нет",
        "без недостатков",
        "не обнаружил",
        "не обнаружила",
        "не обнаружено",
        "не выявил",
        "не выявила",
        "не выявлено",
        "пока не нашел",
        "пока не нашла",
        "пока не обнаружил",
        "пока не обнаружила",
        "никаких",
        "никаких претензий"
    };

    private static readonly HashSet<string> GenericAspects =
    [
        "удобство",
        "функциональность",
        "дизайн",
        "надежность",
        "стабильность"
    ];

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

        var mentionTotals = _aspects.ToDictionary(
            aspect => aspect.Name,
            aspect => positiveMentions[aspect.Name] + negativeMentions[aspect.Name],
            StringComparer.OrdinalIgnoreCase);

        return new ProductAspectSummary
        {
            Pros = BuildSurfaceAspectNames(pros, positiveMentions, negativeMentions, mentionTotals),
            Cons = BuildSurfaceAspectNames(cons, positiveMentions, negativeMentions, mentionTotals),
            Controversial = BuildSurfaceAspectNames(controversial, positiveMentions, negativeMentions, mentionTotals),
            Insights = insights
                .OrderByDescending(i => GetAspectPriorityScore(
                    i.Aspect,
                    i.PositiveMentions,
                    i.NegativeMentions))
                .ThenBy(i => i.Aspect, StringComparer.OrdinalIgnoreCase)
                .ToList()
        };
    }

    private static List<string> OrderAspectNames(
        IEnumerable<string> aspects,
        IReadOnlyDictionary<string, int> positiveMentions,
        IReadOnlyDictionary<string, int> negativeMentions)
    {
        return aspects
            .OrderByDescending(aspect => GetAspectPriorityScore(
                aspect,
                positiveMentions.GetValueOrDefault(aspect),
                negativeMentions.GetValueOrDefault(aspect)))
            .ThenBy(aspect => aspect, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<string> BuildSurfaceAspectNames(
        IEnumerable<string> aspects,
        IReadOnlyDictionary<string, int> positiveMentions,
        IReadOnlyDictionary<string, int> negativeMentions,
        IReadOnlyDictionary<string, int> mentionTotals)
    {
        var ordered = OrderAspectNames(aspects, positiveMentions, negativeMentions);
        if (ordered.Count <= 1)
            return ordered;

        var hasConcreteAspect = ordered.Any(aspect => !GenericAspects.Contains(aspect));
        if (!hasConcreteAspect)
            return ordered;

        var filtered = ordered
            .Where(aspect => !GenericAspects.Contains(aspect)
                             || mentionTotals.GetValueOrDefault(aspect) > 1)
            .ToList();

        return filtered.Count > 0 ? filtered : ordered;
    }

    private static int GetAspectPriorityScore(string aspect, int positiveMentions, int negativeMentions)
    {
        var totalMentions = positiveMentions + negativeMentions;
        var genericPenalty = GenericAspects.Contains(aspect) ? 1 : 0;

        return totalMentions * 10 - genericPenalty;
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
        var patternBody = BuildAliasPatternBody(normalizedAlias);
        var pattern = $@"(?<![\p{{L}}\p{{Nd}}]){patternBody}(?![\p{{L}}\p{{Nd}}])";

        return new Regex(pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    }

    private static string BuildAliasPatternBody(string normalizedAlias)
    {
        var escaped = Regex.Escape(normalizedAlias);
        var flexibleWhitespacePattern = Regex.Replace(escaped, @"\\ ", @"\s+");

        if (!CanUseInflectionAwarePattern(normalizedAlias))
            return flexibleWhitespacePattern;

        var stem = BuildRussianStem(normalizedAlias);
        return Regex.Escape(stem) + @"(?:[а-яё]{0,4})?";
    }

    private static bool CanUseInflectionAwarePattern(string alias)
    {
        if (alias.Length < 5)
            return false;

        return Regex.IsMatch(alias, @"^[а-яё]+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static string BuildRussianStem(string alias)
    {
        foreach (var ending in RussianInflectionEndings)
        {
            if (!alias.EndsWith(ending, StringComparison.OrdinalIgnoreCase))
                continue;

            var stemLength = alias.Length - ending.Length;
            if (stemLength < 4)
                continue;

            return alias[..stemLength];
        }

        return alias;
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
        var pros = ExtractSectionByAliases(
            text,
            ["Плюсы", "Достоинства"],
            ["Минусы", "Недостатки", "Комментарий"]);
        var cons = ExtractSectionByAliases(
            text,
            ["Минусы", "Недостатки"],
            ["Комментарий", "Плюсы", "Достоинства"]);
        var comment = ExtractSectionByAliases(
            text,
            ["Комментарий", "Отзыв"],
            []);

        if (string.IsNullOrWhiteSpace(comment))
            comment = text;

        return new ReviewSections(pros, cons, comment);
    }

    private static string ExtractSectionByAliases(
        string text,
        string[] sectionNames,
        string[] nextSections)
    {
        var nextPattern = nextSections.Length == 0
            ? "$"
            : string.Join("|", nextSections.Select(Regex.Escape));
        var sectionPattern = string.Join("|", sectionNames.Select(Regex.Escape));

        var pattern = $@"(?:^|\s)(?:{sectionPattern})\s+(.*?)(?=\s+(?:{nextPattern})\s+|$)";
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

        var normalized = Regex.Replace(
                consSection.Trim().ToLowerInvariant(),
                @"[^\p{L}\p{Nd}]+",
                " ",
                RegexOptions.CultureInvariant)
            .Trim();

        return !EmptyConsMarkers.Contains(normalized);
    }

    private sealed record AspectMatcher(string Name, IReadOnlyList<Regex> Patterns);
    private sealed record ReviewSections(string Pros, string Cons, string Comment);
}
