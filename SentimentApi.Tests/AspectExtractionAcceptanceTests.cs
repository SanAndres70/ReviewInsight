using ReviewInsight.Application.Models.ML;
using ReviewInsight.Application.Services;
using ReviewInsight.Infrastructure.Services;

namespace SentimentApi.Tests;

public sealed class AspectExtractionAcceptanceTests
{
    [Fact]
    public void Extract_DoesNotRaiseFalsePositiveAspects_FromBroadEverydayWords()
    {
        var service = CreateService();

        var result = service.Extract(
        [
            new()
            {
                Text = "Комментарий Красивый цвет, маленькая кухня, температура внутри нормальная, режимы понятные, стоимость доставки высокая",
                Sentiment = SentimentLabel.Positive
            }
        ]);

        Assert.Empty(result.Pros);
        Assert.Empty(result.Cons);
        Assert.Empty(result.Controversial);
        Assert.DoesNotContain(result.Insights, insight => insight.Aspect == "дизайн");
        Assert.DoesNotContain(result.Insights, insight => insight.Aspect == "нагрев");
        Assert.DoesNotContain(result.Insights, insight => insight.Aspect == "функциональность");
        Assert.DoesNotContain(result.Insights, insight => insight.Aspect == "цена");
    }

    [Fact]
    public void Extract_DoesNotTreat_PhotoAndVideoPlayback_AsCameraAspect()
    {
        var service = CreateService();

        var result = service.Extract(
        [
            new()
            {
                Text = "Комментарий Все фото и видео из путешествий смотрим всей семьёй на большом экране",
                Sentiment = SentimentLabel.Positive
            }
        ]);

        Assert.DoesNotContain(result.Insights, insight => insight.Aspect == "камера");
        Assert.DoesNotContain("камера", result.Pros);
        Assert.DoesNotContain("камера", result.Cons);
        Assert.DoesNotContain("камера", result.Controversial);
    }

    [Fact]
    public void Extract_DoesNotTreat_EqualizerAdjustment_AsSetupAspect()
    {
        var service = CreateService();

        var result = service.Extract(
        [
            new()
            {
                Text = "Комментарий Звук немного настроить эквалайзером - поднять высокие частоты и нормально",
                Sentiment = SentimentLabel.Negative
            }
        ]);

        Assert.DoesNotContain(result.Insights, insight => insight.Aspect == "настройка");
        Assert.DoesNotContain("настройка", result.Pros);
        Assert.DoesNotContain("настройка", result.Cons);
        Assert.DoesNotContain("настройка", result.Controversial);
    }

    [Fact]
    public void Extract_KeepsConcreteProductAspects_OnRealisticReviewText()
    {
        var service = CreateService();

        var result = service.Extract(
        [
            new()
            {
                Text = "Плюсы Яркий экран, батарея держит долго, шум минимальный Минусы Маркий корпус",
                Sentiment = SentimentLabel.Positive
            }
        ]);

        Assert.Contains("экран", result.Pros);
        Assert.Contains("батарея", result.Pros);
        Assert.Contains("шум", result.Pros);
        Assert.Contains("сборка", result.Cons);
    }

    private static RuleBasedAspectExtractionService CreateService()
    {
        return new RuleBasedAspectExtractionService(new JsonAspectDictionaryProvider());
    }
}
