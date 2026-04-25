namespace SentimentApi.Models.DTO;

public class StoreAvailabilityDto
{
    public required string StoreId { get; set; }
    public required string Name { get; set; }
    public required string Address { get; set; }
    public required string Metro { get; set; }
    public required string OpeningHours { get; set; }
    public required string StoreUrl { get; set; }
    public required string MapQuery { get; set; }
    public required string AvailabilityType { get; set; }
    public required string EarliestPickupDate { get; set; }
    public bool IsOpen24Hours { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
}
