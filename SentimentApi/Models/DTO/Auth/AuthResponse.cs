namespace SentimentApi.Models.DTO.Auth;

public sealed class AuthResponse
{
    public required string AccessToken { get; set; }
    public required DateTime ExpiresAtUtc { get; set; }
    public required UserProfileResponse User { get; set; }
}
