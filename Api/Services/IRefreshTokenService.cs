using Core.Entities;

namespace Api.Services;

public interface IRefreshTokenService
{
    (RefreshToken refreshToken, string plainRefreshToken) Create(int userId);
}
