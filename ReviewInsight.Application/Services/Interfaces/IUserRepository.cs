using ReviewInsight.Application.Models.Domain;

namespace ReviewInsight.Application.Services.Interfaces;

public interface IUserRepository
{
    Task<UserAccount?> FindByEmailAsync(string normalizedEmail);
    Task<UserAccount?> FindByIdAsync(Guid userId);
    Task<UserAccount> CreateAsync(UserAccount user);
}
