namespace SentimentApi.Options;

public class ClientUiOptions
{
    public const string SectionName = "ClientUi";

    public string YandexMapsApiKey { get; set; } = string.Empty;
    public int MaxStoresOnMap { get; set; } = 30;
}
