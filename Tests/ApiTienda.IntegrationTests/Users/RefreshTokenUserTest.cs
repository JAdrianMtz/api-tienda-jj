using Api.Configuration;
using Api.Dtos;
using Api.Services;
using ApiTienda.IntegrationTests.Infrastructure;
using Core.Authorization;
using Core.Entities;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.Net.Http.Headers;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;

namespace ApiTienda.IntegrationTests.Users;

[Collection("Integration Tests")]
public class RefreshTokenUserTest : IntegrationTestBase
{
    private readonly string _url = "/api/Users/refresh-token";

    public RefreshTokenUserTest(DatabaseFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task RefreshTokenAsync_WhenTokenIsValid_RevokesCurrentTokenAndReturnsNewToken()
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
        var defaultRole = new Role
        {
            Name = AppRoles.DefaultRole.ToString()
        };
        var userRole = new UserRoles
        {
            Role = defaultRole,
            User = user
        };
        user.UserRoles.Add(userRole);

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
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<LoginResponseDto>();
        Assert.NotNull(body);

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var revokedRefreshToken = context.RefreshTokens
                .FirstOrDefault(rt => rt.UserId == user.Id && rt.RevokedAtUtc.HasValue);
            Assert.NotNull(revokedRefreshToken);
            Assert.True(revokedRefreshToken.RevokedAtUtc > now);

            var activeRefreshTokenCount = await context.RefreshTokens
                .CountAsync(rt => rt.UserId == user.Id && !rt.RevokedAtUtc.HasValue);
            Assert.Equal(1, activeRefreshTokenCount);

            // Lectura y validación del JWT
            var tokenHandler = new JsonWebTokenHandler();
            Assert.True(tokenHandler.CanReadToken(body.AccessToken));
            var accessToken = tokenHandler.ReadJsonWebToken(body.AccessToken);

            // Obtener IOptionsMonitor<JwtBearerOptions> y extraer las opciones para el esquema "Bearer"
            var jwtBearerOptions = Fixture.Factory.Services
                .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
                .Get(JwtBearerDefaults.AuthenticationScheme);
            var validationParameters = jwtBearerOptions.TokenValidationParameters;

            // Validar el token usando la configuración de la aplicación
            var validationResult = await tokenHandler.ValidateTokenAsync(accessToken, validationParameters);
            Assert.True(validationResult.IsValid);
            Assert.Null(validationResult.Exception);

            Assert.Equal(user.Id.ToString(), accessToken.Subject);
            Assert.Equal(user.Email, accessToken.GetClaim("email")?.Value);
            Assert.Equal(defaultRole.Name, accessToken.GetClaim(ClaimTypes.Role)?.Value);

            // Fecha de expiración del JWT está en el futuro y dentro del rango configurado
            var accessTokenExpiration = body.ExpiresAtUtc;
            var jwtSettings = scope.ServiceProvider
                .GetRequiredService<IOptions<JwtSettings>>()
                .Value;

            Assert.True(accessTokenExpiration > now);
            Assert.InRange(
                accessTokenExpiration,
                now.AddMinutes(jwtSettings.AccessTokenExpirationMinutes - 1),
                now.AddMinutes(jwtSettings.AccessTokenExpirationMinutes + 1));

            // Fecha de expiración del response.body coincide con la expiración interna del JWT
            var expectedExpiration = new DateTimeOffset(
                accessTokenExpiration,
                TimeSpan.Zero
            ).ToUnixTimeSeconds();

            var actualExpiration = new DateTimeOffset(
                accessToken.ValidTo,
                TimeSpan.Zero
            ).ToUnixTimeSeconds();

            Assert.Equal(expectedExpiration, actualExpiration);
        }

        // Cookie del Refresh Token
        Assert.True(response.Headers.TryGetValues(HeaderNames.SetCookie, out var cookieHeaders));

        var parsedCookies = SetCookieHeaderValue.ParseList(cookieHeaders.ToList());
        var refreshTokenCookie = parsedCookies.FirstOrDefault(c => c.Name == "refreshToken");

        Assert.NotNull(refreshTokenCookie);
        Assert.False(StringSegment.IsNullOrEmpty(refreshTokenCookie.Value));
        Assert.True(refreshTokenCookie.HttpOnly);
        Assert.Equal(SameSiteMode.Strict, refreshTokenCookie.SameSite);
        Assert.NotNull(refreshTokenCookie.Expires);
    }

    [Fact]
    public async Task RefreshTokenAsync_WhenCookieIsMissing_ReturnsUnauthorized()
    {
        // Arrange
        using var client = Fixture.Factory.CreateClient();

        // Act
        using var response = await client.PostAsync(_url, content: null);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(body);
        Assert.Equal("Refresh token requerido", body.Title);
        Assert.Equal("No se encontró el refresh token en las cookies de la solicitud.", body.Detail);

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var refreshTokenCount = await context.RefreshTokens
                .CountAsync();
            Assert.Equal(0, refreshTokenCount);
        }
    }

    [Fact]
    public async Task RefreshTokenAsync_WhenTokenDoesNotExist_ReturnsUnauthorized()
    {
        // Arrange
        using var client = Fixture.Factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Post, _url);
        request.Headers.Add("Cookie", "refreshToken=RefreshTokenValue");

        // Act
        using var response = await client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(body);
        Assert.Equal("No autenticado", body.Title);

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var refreshTokenCount = await context.RefreshTokens
                .CountAsync();
            Assert.Equal(0, refreshTokenCount);
        }

        // Cookie del Refresh Token eliminada
        Assert.True(response.Headers.TryGetValues(HeaderNames.SetCookie, out var cookieHeaders));

        var parsedCookies = SetCookieHeaderValue.ParseList(cookieHeaders.ToList());
        var refreshTokenCookie = parsedCookies.FirstOrDefault(c => c.Name == "refreshToken");

        Assert.NotNull(refreshTokenCookie);
        Assert.True(StringSegment.IsNullOrEmpty(refreshTokenCookie.Value));
        Assert.Equal(DateTimeOffset.UnixEpoch, refreshTokenCookie.Expires); // 01 Jan 1970 00:00:00 GMT
    }

    [Fact]
    public async Task RefreshTokenAsync_WhenTokenIsRevoked_ReturnsUnauthorized()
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
            refreshToken.CreatedAtUtc = now.AddDays(-2);
            refreshToken.ExpiresAtUtc = now.AddDays(refreshTokenExpirationDays - 2);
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
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(body);
        Assert.Equal("No autenticado", body.Title);

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var activeRefreshToken = await context.RefreshTokens
                .CountAsync(rt => rt.UserId == user.Id && !rt.RevokedAtUtc.HasValue);
            Assert.Equal(0, activeRefreshToken);

            var revokedRefreshToken = context.RefreshTokens
                .FirstOrDefault(rt =>  rt.UserId == user.Id && rt.RevokedAtUtc.HasValue);
            Assert.NotNull(revokedRefreshToken);
            Assert.Equal(revokedDate, revokedRefreshToken.RevokedAtUtc);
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
    public async Task RefreshTokenAsync_WhenTokenIsExpired_ReturnsUnauthorized()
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
            refreshToken.CreatedAtUtc = now.AddDays(-2 * refreshTokenExpirationDays);
            refreshToken.ExpiresAtUtc = now.AddDays(-1 * refreshTokenExpirationDays);
            context.Add(refreshToken);
            await context.SaveChangesAsync();
        }

        using var client = Fixture.Factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Post, _url);
        request.Headers.Add("Cookie", $"refreshToken={plainRefreshToken}");

        // Act
        using var response = await client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(body);
        Assert.Equal("No autenticado", body.Title);

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var activeRefreshToken = await context.RefreshTokens
                .CountAsync(rt => rt.UserId == user.Id && !rt.RevokedAtUtc.HasValue);
            Assert.Equal(0, activeRefreshToken);

            var expiredRefreshToken = context.RefreshTokens
                .FirstOrDefault(rt => rt.UserId == user.Id && rt.RevokedAtUtc.HasValue);
            Assert.NotNull(expiredRefreshToken);
            Assert.True(expiredRefreshToken.RevokedAtUtc > now);
        }

        // Cookie del Refresh Token eliminada
        Assert.True(response.Headers.TryGetValues(HeaderNames.SetCookie, out var cookieHeaders));

        var parsedCookies = SetCookieHeaderValue.ParseList(cookieHeaders.ToList());
        var refreshTokenCookie = parsedCookies.FirstOrDefault(c => c.Name == "refreshToken");

        Assert.NotNull(refreshTokenCookie);
        Assert.True(StringSegment.IsNullOrEmpty(refreshTokenCookie.Value));
        Assert.Equal(DateTimeOffset.UnixEpoch, refreshTokenCookie.Expires);
    }
}
