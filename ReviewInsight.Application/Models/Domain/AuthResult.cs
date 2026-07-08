namespace ReviewInsight.Application.Models.Domain;

public sealed class AuthResult
{
    public required UserAccount User { get; set; }
    public string AccessToken { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
}
