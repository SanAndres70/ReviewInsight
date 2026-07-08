using ReviewInsight.Application.Models.Domain;

namespace ReviewInsight.Application.Services.Interfaces;

public interface IAspectDictionaryProvider
{
    IReadOnlyList<AspectDictionaryEntry> GetAll();
}
