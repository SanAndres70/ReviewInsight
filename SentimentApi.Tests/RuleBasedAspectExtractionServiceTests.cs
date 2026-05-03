using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Application.Models.ML;
using ReviewInsight.Application.Services;
using ReviewInsight.Infrastructure.Services;
using ReviewInsight.Application.Services.Interfaces;

namespace SentimentApi.Tests;

public sealed class RuleBasedAspectExtractionServiceTests
{
    [Fact]
    public void Extract_RecognizesAspectsFromProsAndConsSections()
    {
        var service = CreateService();

        var result = service.Extract(
        [
            new ReviewAnalysis
            {
                Text = "Плюсы Тихий компрессор и вместительный корпус Минусы Маркий корпус",
                Sentiment = SentimentLabel.Positive
            }
        ]);

        Assert.Contains("шум", result.Pros);
        Assert.Contains("сборка", result.Controversial);

        var noiseInsight = Assert.Single(result.Insights.Where(i => i.Aspect == "шум"));
        Assert.Equal(1, noiseInsight.PositiveMentions);
        Assert.Equal(0, noiseInsight.NegativeMentions);
    }

    [Fact]
    public void Extract_RecognizesAlternativeSectionNames_DostoinstvaINedostatki()
    {
        var service = CreateService();

        var result = service.Extract(
        [
            new ReviewAnalysis
            {
                Text = "Достоинства Яркий экран и удобный интерфейс Недостатки Слабая батарея",
                Sentiment = SentimentLabel.Positive
            }
        ]);

        Assert.Contains("экран", result.Pros);
        Assert.DoesNotContain("удобство", result.Pros);
        Assert.Contains(result.Insights, insight => insight.Aspect == "удобство");
        Assert.Contains("батарея", result.Cons);
    }

    [Fact]
    public void Extract_UsesCommentSentiment_WhenStructuredSectionsDoNotContainAspect()
    {
        var service = CreateService();

        var result = service.Extract(
        [
            new ReviewAnalysis
            {
                Text = "Комментарий Экран тусклый, батарея держит мало",
                Sentiment = SentimentLabel.Negative
            }
        ]);

        Assert.Contains("экран", result.Cons);
        Assert.Contains("батарея", result.Cons);
    }

    [Fact]
    public void Extract_DoesNotTreat_MinusNet_AsNegativeAspectMention()
    {
        var service = CreateService();

        var result = service.Extract(
        [
            new ReviewAnalysis
            {
                Text = "Плюсы Удобная настройка Минусы нет",
                Sentiment = SentimentLabel.Positive
            }
        ]);

        Assert.Contains("настройка", result.Pros);
        Assert.DoesNotContain("настройка", result.Cons);
    }

    [Fact]
    public void Extract_RecognizesRussianInflectedForms_InCommentSection()
    {
        var service = CreateService();

        var result = service.Extract(
        [
            new ReviewAnalysis
            {
                Text = "Комментарий Батарею хватает на день, экраном доволен.",
                Sentiment = SentimentLabel.Positive
            }
        ]);

        Assert.Contains("батарея", result.Pros);
        Assert.Contains("экран", result.Pros);
    }

    [Fact]
    public void Extract_DoesNotTreat_NetNedostatkov_AsMeaningfulConsSection()
    {
        var service = CreateService();

        var result = service.Extract(
        [
            new ReviewAnalysis
            {
                Text = "Плюсы Удобная настройка Минусы Нет недостатков",
                Sentiment = SentimentLabel.Positive
            }
        ]);

        Assert.Contains("настройка", result.Pros);
        Assert.DoesNotContain("настройка", result.Controversial);
        Assert.DoesNotContain("настройка", result.Cons);
    }

    [Fact]
    public void Extract_MarksAspectAsControversial_WhenPositiveAndNegativeMentionsExist()
    {
        var service = CreateService();

        var result = service.Extract(
        [
            new ReviewAnalysis
            {
                Text = "Плюсы Батарея держит долго",
                Sentiment = SentimentLabel.Positive
            },
            new ReviewAnalysis
            {
                Text = "Минусы Батарея разряжается быстро",
                Sentiment = SentimentLabel.Negative
            }
        ]);

        Assert.Contains("батарея", result.Controversial);

        var batteryInsight = Assert.Single(result.Insights.Where(i => i.Aspect == "батарея"));
        Assert.Equal(1, batteryInsight.PositiveMentions);
        Assert.Equal(1, batteryInsight.NegativeMentions);
        Assert.Equal("Mixed", batteryInsight.DominantSentiment);
        Assert.NotEmpty(batteryInsight.PositiveExamples);
        Assert.NotEmpty(batteryInsight.NegativeExamples);
    }

    [Fact]
    public void Extract_HidesSingleMentionGenericAspect_FromSurfaceLists_WhenConcreteAspectExists()
    {
        var service = CreateService();

        var result = service.Extract(
        [
            new ReviewAnalysis
            {
                Text = "Плюсы Яркий экран и удобный интерфейс",
                Sentiment = SentimentLabel.Positive
            }
        ]);

        Assert.Equal(["экран"], result.Pros);
        Assert.Equal("экран", result.Insights[0].Aspect);
        Assert.Equal("удобство", result.Insights[1].Aspect);
    }

    [Fact]
    public void Extract_KeepsGenericAspect_WhenItHasRepeatedMentions()
    {
        var service = CreateService();

        var result = service.Extract(
        [
            new ReviewAnalysis
            {
                Text = "Плюсы Удобный интерфейс и понятное меню",
                Sentiment = SentimentLabel.Positive
            },
            new ReviewAnalysis
            {
                Text = "Плюсы Очень удобный в использовании",
                Sentiment = SentimentLabel.Positive
            }
        ]);

        Assert.Contains("удобство", result.Pros);
    }

    private static RuleBasedAspectExtractionService CreateService()
    {
        return new RuleBasedAspectExtractionService(new StubAspectDictionaryProvider());
    }

    private sealed class StubAspectDictionaryProvider : IAspectDictionaryProvider
    {
        public IReadOnlyList<AspectDictionaryEntry> GetAll()
        {
            return
            [
                new AspectDictionaryEntry
                {
                    Name = "батарея",
                    Aliases = ["батарея", "аккумулятор", "заряд"]
                },
                new AspectDictionaryEntry
                {
                    Name = "экран",
                    Aliases = ["экран", "дисплей", "яркий"]
                },
                new AspectDictionaryEntry
                {
                    Name = "удобство",
                    Aliases = ["удобный", "удобная", "интерфейс"]
                },
                new AspectDictionaryEntry
                {
                    Name = "настройка",
                    Aliases = ["настройка", "настроить"]
                },
                new AspectDictionaryEntry
                {
                    Name = "шум",
                    Aliases = ["тихий", "шум", "шумный"]
                },
                new AspectDictionaryEntry
                {
                    Name = "сборка",
                    Aliases = ["корпус", "пластик"]
                },
                new AspectDictionaryEntry
                {
                    Name = "функциональность",
                    Aliases = ["функции", "возможности"]
                }
            ];
        }
    }
}
