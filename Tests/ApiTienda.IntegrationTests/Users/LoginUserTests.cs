using Api.Configuration;
using Api.Dtos;
using ApiTienda.IntegrationTests.Infrastructure;
using Core.Authorization;
using Core.Entities;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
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
public class LoginUserTests : IntegrationTestBase
{
    private readonly string _url = "/api/Users/login";

    public LoginUserTests(DatabaseFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task LoginAsync_WhenCredentialsAreValid_CreatesRefreshTokenAndReturnsAccessToken()
    {
        // Arrange
        var userLoginDto = new UserLoginDto
        {
            Username = "Username",
            Password = "aA123456!"
        };
        var user = new User
        {
            Name = "Name",
            LastName = "LastName",
            Username = userLoginDto.Username,
            Email = "mail@mail.com"
        };
        var defaultRole = new Role
        {
            Name = AppRoles.DefaultRole.ToString()
        };
        var userRole = new UserRoles
        { 
            Role =  defaultRole,
            User = user
        };
        user.UserRoles.Add(userRole);

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var passwordHasher = scope.ServiceProvider
                .GetRequiredService<IPasswordHasher<User>>();
            user.PasswordHash = passwordHasher.HashPassword(user, userLoginDto.Password);

            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            context.Add(user);
            await context.SaveChangesAsync();
        }

        using var client = Fixture.Factory.CreateClient();

        // Act
        using var response = await client.PostAsJsonAsync(
            _url,
            userLoginDto);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<LoginResponseDto>();
        Assert.NotNull(body);

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var refreshTokenExists = await context.RefreshTokens
                .AnyAsync(rt => rt.User.Username == userLoginDto.Username);
            Assert.True(refreshTokenExists);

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
            var now = DateTime.UtcNow;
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
    public async Task LoginAsync_WhenUserDoesNotExist_ReturnsUnauthorized()
    {
        // Arrange
        var userLoginDto = new UserLoginDto
        {
            Username = "Username",
            Password = "aA123456!"
        };

        using var client = Fixture.Factory.CreateClient();

        // Act
        using var response = await client.PostAsJsonAsync(
            _url,
            userLoginDto);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(body);
        Assert.Equal("Credenciales incorrectas", body.Title);
        Assert.Equal("El nombre de usuario o la contraseña son incorrectos.", body.Detail);

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var refreshTokenExists = await context.RefreshTokens
                .AnyAsync(rt => rt.User.Username == userLoginDto.Username);
            Assert.False(refreshTokenExists);
        }
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordIsIncorrect_ReturnsUnauthorized()
    {
        // Arrange
        var userLoginDto = new UserLoginDto
        {
            Username = "Username",
            Password = "aA123456!"
        };
        var user = new User
        {
            Name = "Name",
            LastName = "LastName",
            Username = userLoginDto.Username,
            Email = "mail@mail.com"
        };
        var realPassword = "RealPassword12345!";

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var passwordHasher = scope.ServiceProvider
                .GetRequiredService<IPasswordHasher<User>>();
            user.PasswordHash = passwordHasher.HashPassword(user, realPassword);

            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            context.Add(user);
            await context.SaveChangesAsync();
        }

        using var client = Fixture.Factory.CreateClient();

        // Act
        using var response = await client.PostAsJsonAsync(
            _url,
            userLoginDto);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(body);
        Assert.Equal("Credenciales incorrectas", body.Title);
        Assert.Equal("El nombre de usuario o la contraseña son incorrectos.", body.Detail);

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var userExists = await context.Users
                .AnyAsync(u => u.Username == userLoginDto.Username);
            Assert.True(userExists);

            var refreshTokenExists = await context.RefreshTokens
                .AnyAsync(rt => rt.User.Username == userLoginDto.Username);
            Assert.False(refreshTokenExists);
        }
    }
}
