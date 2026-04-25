namespace SentimentApi.Models.DTO.Auth;

public sealed class RegisterRequest
{
    public required string Email { get; set; }
    public required string Password { get; set; }
    public required string DisplayName { get; set; }
}
