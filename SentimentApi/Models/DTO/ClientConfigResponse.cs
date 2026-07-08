namespace SentimentApi.Models.DTO;

public sealed class ClientConfigResponse
{
    public required string YandexMapsApiKey { get; init; }
    public bool HasYandexMapsApiKey { get; init; }
    public int MaxStoresOnMap { get; init; }
}
