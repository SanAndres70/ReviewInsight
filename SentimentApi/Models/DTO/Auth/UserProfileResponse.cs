namespace SentimentApi.Models.DTO.Auth;

public sealed class UserProfileResponse
{
    public required Guid Id { get; set; }
    public required string Email { get; set; }
    public required string DisplayName { get; set; }
    public required DateTime CreatedAtUtc { get; set; }
}
