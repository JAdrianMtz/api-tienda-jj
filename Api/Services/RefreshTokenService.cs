using Api.Configuration;
using Core.Entities;
using Core.Interfaces;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;

namespace Api.Services;

public class RefreshTokenService : IRefreshTokenService
{
    private readonly IRefreshTokenHasher _tokenHasher;
    private readonly JwtSettings _jwtSettings;

    public RefreshTokenService(IRefreshTokenHasher tokenHasher, IOptions<JwtSettings> jwtSettingsOptions)
    {
        _tokenHasher = tokenHasher;
        _jwtSettings = jwtSettingsOptions.Value;
    }

    public (RefreshToken refreshToken, string plainRefreshToken) Create(int userId)
    {
        var randomNumber = new byte[32];
        using (var generator = RandomNumberGenerator.Create())
        {
            generator.GetBytes(randomNumber);
            var utcNow = DateTime.UtcNow;
            var token = Convert.ToBase64String(randomNumber);

            return (new RefreshToken
            {
                UserId = userId,
                TokenHash = _tokenHasher.ComputeHash(token),
                CreatedAtUtc = utcNow,
                ExpiresAtUtc = utcNow.AddDays(_jwtSettings.RefreshTokenExpirationDays)
            }, token);
        }
    }
}
