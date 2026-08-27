using Clarity.Domain.Entities;

namespace Clarity.Api.Auth;

public interface ITokenService
{
    string GenerateAccessToken(Player player);
    string GenerateRefreshToken();
}
