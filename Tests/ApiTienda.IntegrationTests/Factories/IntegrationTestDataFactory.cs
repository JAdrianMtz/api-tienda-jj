using Api.Configuration;
using Api.Services;
using Core.Authorization;
using Core.Entities;
using Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ApiTienda.IntegrationTests.Factories;

public class IntegrationTestDataFactory
{
    private readonly IServiceScopeFactory _scopeFactory;

    public IntegrationTestDataFactory(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task<Role> CreateDefaultRoleAsync()
    {
        await using var scope = _scopeFactory.CreateAsyncScope();

        var context = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var role = new Role
        {
            Name = AppRoles.DefaultRole.ToString()
        };

        context.Roles.Add(role);
        await context.SaveChangesAsync();

        return role;
    }

    public async Task<User> CreateUserAsync(
        string username = "Username",
        string password = "aA123456!",
        string name = "Name",
        string lastName = "LastName",
        string? email = null)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();

        var services = scope.ServiceProvider;

        var context = services
            .GetRequiredService<ApplicationDbContext>();

        var passwordHasher = services
            .GetRequiredService<IPasswordHasher<User>>();

        var user = new User
        {
            Name = name,
            LastName = lastName,
            Username = username,
            Email = email ?? $"{username}@mail.com"
        };

        user.PasswordHash = passwordHasher.HashPassword(user, password);

        context.Users.Add(user);
        await context.SaveChangesAsync();

        return user;
    }

    public async Task AssignDefaultRoleAsync(User user)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();

        var context = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var role = await context.Roles
            .SingleOrDefaultAsync(r => r.Name == AppRoles.DefaultRole.ToString());

        if (role is null)
        {
            throw new InvalidOperationException(
                $"The default role '{AppRoles.DefaultRole}' does not exist.");
        }

        context.Set<UserRoles>().Add(new UserRoles
        {
            UserId = user.Id,
            RoleId = role.Id
        });

        await context.SaveChangesAsync();
    }

    public async Task<(RefreshToken refreshToken, string plainRefreshToken)> CreateRefreshTokenAsync(
        int userId,
        TimeSpan? createdAgo = null,
        TimeSpan? expiredAgo = null,
        DateTime? revokedAtUtc = null)
    {
        var now = DateTime.UtcNow;
        var creationAge = createdAgo ?? TimeSpan.Zero;

        if (creationAge < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(createdAgo));
        }

        if (expiredAgo.HasValue && expiredAgo.Value < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(expiredAgo));
        }

        var createdAtUtc = now.Subtract(creationAge);

        if (revokedAtUtc.HasValue &&
            (revokedAtUtc.Value < createdAtUtc || revokedAtUtc.Value > now))
        {
            throw new ArgumentOutOfRangeException(nameof(revokedAtUtc));
        }

        await using var scope = _scopeFactory.CreateAsyncScope();

        var services = scope.ServiceProvider;

        var refreshTokenService = services
            .GetRequiredService<IRefreshTokenService>();

        var context = services
            .GetRequiredService<ApplicationDbContext>();

        var jwtSettings = services
            .GetRequiredService<IOptions<JwtSettings>>()
            .Value;

        var (refreshToken, plainRefreshToken) = refreshTokenService.Create(userId);

        refreshToken.CreatedAtUtc = createdAtUtc;
        refreshToken.ExpiresAtUtc = expiredAgo.HasValue
            ? now.Subtract(expiredAgo.Value)
            : createdAtUtc.AddDays(jwtSettings.RefreshTokenExpirationDays);

        if (refreshToken.ExpiresAtUtc <= refreshToken.CreatedAtUtc)
        {
            throw new ArgumentException(
                "The expiration date must be later than the creation date.",
                nameof(expiredAgo));
        }

        refreshToken.RevokedAtUtc = revokedAtUtc;

        context.RefreshTokens.Add(refreshToken);
        await context.SaveChangesAsync();

        return (refreshToken, plainRefreshToken);
    }
}
