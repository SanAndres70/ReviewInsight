using ReviewInsight.Application.Models.Domain;

namespace ReviewInsight.Application.Services.Interfaces;

public interface ITokenService
{
    AuthResult CreateAuthResult(UserAccount user);
}
