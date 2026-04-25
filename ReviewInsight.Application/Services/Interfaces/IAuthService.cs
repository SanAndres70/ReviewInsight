using ReviewInsight.Application.Models.Domain;

namespace ReviewInsight.Application.Services.Interfaces;

public interface IAuthService
{
    Task<AuthResult> RegisterAsync(RegisterUserCommand command);
    Task<AuthResult> LoginAsync(LoginUserCommand command);
    Task<UserAccount> GetRequiredUserByIdAsync(Guid userId);
}
