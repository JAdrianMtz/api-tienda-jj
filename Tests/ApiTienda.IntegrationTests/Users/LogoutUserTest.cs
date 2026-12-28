using ApiTienda.IntegrationTests.Helpers;
using ApiTienda.IntegrationTests.Infrastructure;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
        var user = await DataFactory.CreateUserAsync();
        var (refreshToken, plainRefreshToken) = await DataFactory.CreateRefreshTokenAsync(
            user.Id,
            createdAgo: TimeSpan.FromDays(1));

        using var client = Fixture.Factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Post, _url);
        request.Headers.Add("Cookie", $"refreshToken={plainRefreshToken}");

        var now = DateTime.UtcNow;

        // Act
        using var response = await client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(refreshToken.ExpiresAtUtc > now);
        Assert.True(refreshToken.RevokedAtUtc is null);

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var revokedRefreshToken = await context.RefreshTokens
                .SingleOrDefaultAsync(rt => rt.UserId == user.Id && rt.RevokedAtUtc.HasValue);
            Assert.NotNull(revokedRefreshToken);
            Assert.True(revokedRefreshToken.RevokedAtUtc > now);

            var activeRefreshTokenCount = await context.RefreshTokens
                .CountAsync(rt => rt.UserId == user.Id && !rt.RevokedAtUtc.HasValue);
            Assert.Equal(0, activeRefreshTokenCount);
        }

        // Cookie del Refresh Token eliminada
        HttpResponseAssertions.AssertRefreshTokenCookieDeleted(response);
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
        HttpResponseAssertions.AssertRefreshTokenCookieDeleted(response);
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

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var refreshTokenCount = await context.RefreshTokens
                .CountAsync();
            Assert.Equal(0, refreshTokenCount);
        }

        // Cookie del Refresh Token eliminada
        HttpResponseAssertions.AssertRefreshTokenCookieDeleted(response);
    }

    [Fact]
    public async Task LogoutAsync_WhenTokenIsRevoked_DeletesCookieAndReturnsNoContent()
    {
        // Arrange
        var now = DateTime.UtcNow;
        var revokedDate = now.AddDays(-1);

        var user = await DataFactory.CreateUserAsync();
        var (refreshToken, plainRefreshToken) = await DataFactory.CreateRefreshTokenAsync(
            user.Id,
            createdAgo: TimeSpan.FromDays(2),
            revokedAtUtc: revokedDate);

        using var client = Fixture.Factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Post, _url);
        request.Headers.Add("Cookie", $"refreshToken={plainRefreshToken}");

        // Act
        using var response = await client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(refreshToken.RevokedAtUtc.HasValue);

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var revokedRefreshToken = await context.RefreshTokens
                .SingleOrDefaultAsync(rt => rt.UserId == user.Id && rt.RevokedAtUtc.HasValue);
            Assert.NotNull(revokedRefreshToken);
            Assert.True(revokedRefreshToken.ExpiresAtUtc > now);
            Assert.Equal(revokedDate, revokedRefreshToken.RevokedAtUtc);
        }

        // Cookie del Refresh Token eliminada
        HttpResponseAssertions.AssertRefreshTokenCookieDeleted(response);
    }
}
