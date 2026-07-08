using ReviewInsight.Application.Models.Domain;

namespace ReviewInsight.Application.Services.Interfaces;

public interface IPasswordHashService
{
    string HashPassword(UserAccount user, string password);
    bool VerifyPassword(UserAccount user, string hashedPassword, string providedPassword);
}
