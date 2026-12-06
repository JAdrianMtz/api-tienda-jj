using Core.Entities;

namespace Api.Services;

public interface IAccessTokenService
{
    (string accessToken, DateTime expiresAtUtc) Build(User user);
}
