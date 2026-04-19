using SentimentApi.Models.Domain;

namespace SentimentApi.Services.Interfaces;

public interface IAspectDictionaryProvider
{
    IReadOnlyList<AspectDictionaryEntry> GetAll();
}
