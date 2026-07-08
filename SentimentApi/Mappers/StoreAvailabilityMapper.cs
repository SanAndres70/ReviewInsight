using ReviewInsight.Application.Models.Domain;
using SentimentApi.Models.DTO;

namespace SentimentApi.Mappers;

public static class StoreAvailabilityMapper
{
    public static StoreAvailabilityDto ToDto(StoreAvailability domain)
    {
        return new StoreAvailabilityDto
        {
            StoreId = domain.StoreId,
            Name = domain.Name,
            Address = domain.Address,
            Metro = domain.Metro,
            OpeningHours = domain.OpeningHours,
            StoreUrl = domain.StoreUrl,
            MapQuery = domain.MapQuery,
            AvailabilityType = domain.AvailabilityType,
            EarliestPickupDate = domain.EarliestPickupDate,
            IsOpen24Hours = domain.IsOpen24Hours,
            Latitude = domain.Latitude,
            Longitude = domain.Longitude
        };
    }

    public static StoreAvailability ToDomain(StoreAvailabilityDto dto)
    {
        return new StoreAvailability
        {
            StoreId = dto.StoreId,
            Name = dto.Name,
            Address = dto.Address,
            Metro = dto.Metro,
            OpeningHours = dto.OpeningHours,
            StoreUrl = dto.StoreUrl,
            MapQuery = dto.MapQuery,
            AvailabilityType = dto.AvailabilityType,
            EarliestPickupDate = dto.EarliestPickupDate,
            IsOpen24Hours = dto.IsOpen24Hours,
            Latitude = dto.Latitude,
            Longitude = dto.Longitude
        };
    }
}
