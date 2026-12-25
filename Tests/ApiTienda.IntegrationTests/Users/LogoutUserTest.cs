using Api.Configuration;
using Api.Services;
using ApiTienda.IntegrationTests.Infrastructure;
using Azure;
using Azure.Core;
using Core.Entities;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;
using System.Net;

namespace ApiTienda.IntegrationTests.Users;

[Collection("Integration Tests")]
public class LogoutUserTest : IntegrationTestBase
{
    private readonly string _url = "/api/Users/logout";

    public LogoutUserTest(DatabaseFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task LogoutAsync_WhenTokenIsValid_RevokesTokenAndDeletesCookie()
    {
        // Arrange
        var now = DateTime.UtcNow;

        var user = new User
        {
            Name = "Name",
            LastName = "LastName",
            Username = "Username",
            Email = "mail@mail.com",
            PasswordHash = "Password"
        };

        var plainRefreshToken = "";

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var jwtSettings = scope.ServiceProvider
                .GetRequiredService<IOptions<JwtSettings>>()
                .Value;
            var refreshTokenExpirationDays = jwtSettings.RefreshTokenExpirationDays;

            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            context.Add(user);
            await context.SaveChangesAsync();

            var tokenHasher = scope.ServiceProvider
                .GetRequiredService<IRefreshTokenService>();

            var (refreshToken, token) = tokenHasher.Create(user.Id);
            plainRefreshToken = token;
            refreshToken.CreatedAtUtc = now.AddDays(-1);
            refreshToken.ExpiresAtUtc = now.AddDays(refreshTokenExpirationDays - 1);
            context.Add(refreshToken);
            await context.SaveChangesAsync();
        }

        using var client = Fixture.Factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Post, _url);
        request.Headers.Add("Cookie", $"refreshToken={plainRefreshToken}");

        // Act
        using var response = await client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var revokedRefreshToken = await context.RefreshTokens
                .FirstOrDefaultAsync(rt => rt.UserId == user.Id && rt.RevokedAtUtc.HasValue);
            Assert.NotNull(revokedRefreshToken);
            Assert.True(revokedRefreshToken.RevokedAtUtc > now);

            var activeRefreshTokenCount = await context.RefreshTokens
                .CountAsync(rt => rt.UserId == user.Id && !rt.RevokedAtUtc.HasValue);
            Assert.Equal(0, activeRefreshTokenCount);
        }

        // Cookie del Refresh Token eliminada
        Assert.True(response.Headers.TryGetValues(HeaderNames.SetCookie, out var cookieHeaders));

        var parsedCookies = SetCookieHeaderValue.ParseList(cookieHeaders.ToList());
        var refreshTokenCookie = parsedCookies.FirstOrDefault(c => c.Name == "refreshToken");

        Assert.NotNull(refreshTokenCookie);
        Assert.True(StringSegment.IsNullOrEmpty(refreshTokenCookie.Value));
        Assert.Equal(DateTimeOffset.UnixEpoch, refreshTokenCookie.Expires);
    }

    [Fact]
    public async Task LogoutAsync_WhenCookieIsMissing_DeletesCookieAndReturnsNoContent()
    {
        // Arrange
        using var client = Fixture.Factory.CreateClient();

        // Act
        using var response = await client.PostAsync(_url, content: null);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        // Cookie del Refresh Token eliminada
        Assert.True(response.Headers.TryGetValues(HeaderNames.SetCookie, out var cookieHeaders));

        var parsedCookies = SetCookieHeaderValue.ParseList(cookieHeaders.ToList());
        var refreshTokenCookie = parsedCookies.FirstOrDefault(c => c.Name == "refreshToken");

        Assert.NotNull(refreshTokenCookie);
        Assert.True(StringSegment.IsNullOrEmpty(refreshTokenCookie.Value));
        Assert.Equal(DateTimeOffset.UnixEpoch, refreshTokenCookie.Expires);
    }

    [Fact]
    public async Task LogoutAsync_WhenTokenDoesNotExist_DeletesCookieAndReturnsNoContent()
    {
        // Arrange
        using var client = Fixture.Factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Post, _url);
        request.Headers.Add("Cookie", "refreshToken=RefreshTokenValue");

        // Act
        using var response = await client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        // Cookie del Refresh Token eliminada
        Assert.True(response.Headers.TryGetValues(HeaderNames.SetCookie, out var cookieHeaders));

        var parsedCookies = SetCookieHeaderValue.ParseList(cookieHeaders.ToList());
        var refreshTokenCookie = parsedCookies.FirstOrDefault(c => c.Name == "refreshToken");

        Assert.NotNull(refreshTokenCookie);
        Assert.True(StringSegment.IsNullOrEmpty(refreshTokenCookie.Value));
        Assert.Equal(DateTimeOffset.UnixEpoch, refreshTokenCookie.Expires);
    }

    [Fact]
    public async Task LogoutAsync_WhenTokenIsRevoked_DeletesCookieAndReturnsNoContent()
    {
        // Arrange
        var now = DateTime.UtcNow;
        var revokedDate = now.AddDays(-1);

        var user = new User
        {
            Name = "Name",
            LastName = "LastName",
            Username = "Username",
            Email = "mail@mail.com",
            PasswordHash = "Password"
        };

        var plainRefreshToken = "";

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var jwtSettings = scope.ServiceProvider
                .GetRequiredService<IOptions<JwtSettings>>()
                .Value;
            var refreshTokenExpirationDays = jwtSettings.RefreshTokenExpirationDays;

            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            context.Add(user);
            await context.SaveChangesAsync();

            var tokenHasher = scope.ServiceProvider
                .GetRequiredService<IRefreshTokenService>();

            var (refreshToken, token) = tokenHasher.Create(user.Id);
            plainRefreshToken = token;
            refreshToken.CreatedAtUtc = now.AddDays(-1);
            refreshToken.ExpiresAtUtc = now.AddDays(refreshTokenExpirationDays - 1);
            refreshToken.RevokedAtUtc = revokedDate;
            context.Add(refreshToken);
            await context.SaveChangesAsync();
        }

        using var client = Fixture.Factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Post, _url);
        request.Headers.Add("Cookie", $"refreshToken={plainRefreshToken}");

        // Act
        using var response = await client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        // Cookie del Refresh Token eliminada
        Assert.True(response.Headers.TryGetValues(HeaderNames.SetCookie, out var cookieHeaders));

        var parsedCookies = SetCookieHeaderValue.ParseList(cookieHeaders.ToList());
        var refreshTokenCookie = parsedCookies.FirstOrDefault(c => c.Name == "refreshToken");

        Assert.NotNull(refreshTokenCookie);
        Assert.True(StringSegment.IsNullOrEmpty(refreshTokenCookie.Value));
        Assert.Equal(DateTimeOffset.UnixEpoch, refreshTokenCookie.Expires);
    }
}
