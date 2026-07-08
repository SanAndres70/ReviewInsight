using ReviewInsight.Application.Models.Domain;
using SentimentApi.Models.DTO.Auth;

namespace SentimentApi.Mappers;

public static class AuthMapper
{
    public static RegisterUserCommand ToCommand(RegisterRequest request)
    {
        return new RegisterUserCommand
        {
            Email = request.Email,
            Password = request.Password,
            DisplayName = request.DisplayName
        };
    }

    public static LoginUserCommand ToCommand(LoginRequest request)
    {
        return new LoginUserCommand
        {
            Email = request.Email,
            Password = request.Password
        };
    }

    public static AuthResponse ToDto(AuthResult result)
    {
        return new AuthResponse
        {
            AccessToken = result.AccessToken,
            ExpiresAtUtc = result.ExpiresAtUtc,
            User = ToDto(result.User)
        };
    }

    public static UserProfileResponse ToDto(UserAccount user)
    {
        return new UserProfileResponse
        {
            Id = user.Id,
            Email = user.Email,
            DisplayName = user.DisplayName,
            CreatedAtUtc = user.CreatedAtUtc
        };
    }
}
