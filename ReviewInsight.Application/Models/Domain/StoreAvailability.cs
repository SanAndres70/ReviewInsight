namespace ReviewInsight.Application.Models.Domain;

public class StoreAvailability
{
    public string StoreId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Metro { get; set; } = string.Empty;
    public string OpeningHours { get; set; } = string.Empty;
    public string StoreUrl { get; set; } = string.Empty;
    public string MapQuery { get; set; } = string.Empty;
    public string AvailabilityType { get; set; } = string.Empty;
    public string EarliestPickupDate { get; set; } = string.Empty;
    public bool IsOpen24Hours { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
}
