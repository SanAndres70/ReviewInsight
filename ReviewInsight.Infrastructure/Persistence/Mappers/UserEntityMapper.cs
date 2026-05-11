using ReviewInsight.Application.Models.Domain;
using ReviewInsight.Infrastructure.Persistence.Entities;

namespace ReviewInsight.Infrastructure.Persistence.Mappers;

internal static class UserEntityMapper
{
    public static UserEntity ToEntity(UserAccount user)
    {
        return new UserEntity
        {
            Id = user.Id,
            Email = user.Email,
            DisplayName = user.DisplayName,
            PasswordHash = user.PasswordHash,
            CreatedAtUtc = user.CreatedAtUtc
        };
    }

    public static UserAccount ToDomain(UserEntity entity)
    {
        return new UserAccount
        {
            Id = entity.Id,
            Email = entity.Email,
            DisplayName = entity.DisplayName,
            PasswordHash = entity.PasswordHash,
            CreatedAtUtc = entity.CreatedAtUtc
        };
    }
}
