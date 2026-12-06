using Core.Entities;

namespace Api.Services;

public interface IRefreshTokenService
{
    (RefreshToken refreshToken, string plainToken) Create(int userId);
}
