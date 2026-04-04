using SentimentApi.Models.Domain;
using SentimentApi.Models.DTO;
using SentimentApi.Models.ML;
using SentimentApi.Services.Interfaces;

namespace SentimentApi.Services;

public class RuleBasedAspectExtractionService : IAspectExtractionService
{
    private readonly List<string> _aspects =
    [
        "батарея",
        "экран",
        "камера",
        "производительность",
        "звук",
        "дизайн",
        "сборка",
        "нагрев",
        "шум",
        "скорость"
    ];

    public ProductAspectSummary Extract(IEnumerable<AnalyzedReview> reviews)
    {
        var positiveMentions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var negativeMentions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var aspect in _aspects)
        {
            positiveMentions[aspect] = 0;
            negativeMentions[aspect] = 0;
        }

        foreach (var review in reviews)
        {
            var text = review.Text.ToLowerInvariant();

            foreach (var aspect in _aspects)
            {
                if (!text.Contains(aspect))
                    continue;

                if (review.Sentiment == SentimentLabel.Positive)
                    positiveMentions[aspect]++;

                if (review.Sentiment == SentimentLabel.Negative)
                    negativeMentions[aspect]++;
            }
        }

        var pros = new List<string>();
        var cons = new List<string>();
        var controversial = new List<string>();

        foreach (var aspect in _aspects)
        {
            var pos = positiveMentions[aspect];
            var neg = negativeMentions[aspect];

            if (pos > 0 && neg == 0)
                pros.Add(aspect);
            else if (neg > 0 && pos == 0)
                cons.Add(aspect);
            else if (pos > 0 && neg > 0)
                controversial.Add(aspect);
        }

        return new ProductAspectSummary
        {
            Pros = pros,
            Cons = cons,
            Controversial = controversial
        };
    }
}