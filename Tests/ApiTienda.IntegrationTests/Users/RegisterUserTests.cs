using Api.Dtos;
using ApiTienda.IntegrationTests.Infrastructure;
using Core.Authorization;
using Core.Entities;
using Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace ApiTienda.IntegrationTests.Users;

[Collection("Integration Tests")]
public class RegisterUserTests : IntegrationTestBase
{
    private readonly string _url = "/api/Users/register";

    public RegisterUserTests(DatabaseFixture fixture) : base(fixture) 
    {
    }

    [Fact]
    public async Task RegisterAsync_WhenDataIsValid_PersistsUserAndReturnsCreated()
    {
        // Arrange
        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var defaultRole = new Role 
            {
                Name = AppRoles.DefaultRole.ToString()
            };

            context.Add(defaultRole);
            await context.SaveChangesAsync();
        }

        var userRegisterDto = new UserRegisterDto
        {
            Name = "Name",
            LastName = "LastName",
            Username = "Username",
            Email = "mail@mail.com",
            Password = "aA123456!"
        };

        using var client = Fixture.Factory.CreateClient();

        // Act
        using var response = await client.PostAsJsonAsync(
            _url,
            userRegisterDto);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<RegisterResponse>();

        Assert.NotNull(body);
        Assert.Equal("Usuario registrado correctamente", body.Message);

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();
            var userExists = await context.Users.
                AnyAsync(u => u.Username == userRegisterDto.Username);

            Assert.True(userExists);

            var hasDefaultRole = await context.Set<UserRoles>()
                .AnyAsync(ur =>
                    ur.User.Username == userRegisterDto.Username &&
                    ur.Role.Name == AppRoles.DefaultRole.ToString());

            Assert.True(hasDefaultRole);
        }
    }

    [Fact]
    public async Task RegisterAsync_WhenUsernameAlreadyExists_ReturnsConflict()
    {
        // Arrange
        var user = new User
        {
            Name = "Name",
            LastName = "LastName",
            Username = "Username",
            Email = "mail@mail.com"
        };
        var userRegisterDto = new UserRegisterDto
        {
            Name = "Name",
            LastName = "LastName",
            Username = "Username",
            Email = "mail@mail.com",
            Password = "aA123456!"
        };

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            context.Add(user);
            await context.SaveChangesAsync();
        }

        using var client = Fixture.Factory.CreateClient();

        // Act
        using var response = await client.PostAsJsonAsync(
            _url,
            userRegisterDto);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        Assert.NotNull(body);
        Assert.Equal("Conflicto al registrar usuario", body.Title);
        Assert.Equal("El nombre de usuario no está disponible.", body.Detail);

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var existingUsersCount = await context.Users
                .CountAsync(u => u.Username == userRegisterDto.Username);

            Assert.Equal(1, existingUsersCount);
        }
    }

    [Fact]
    public async Task RegisterAsync_WhenDefaultRoleDoesNotExist_ReturnsInternalServerError()
    {
        // Arrange
        var userRegisterDto = new UserRegisterDto
        {
            Name = "Name",
            LastName = "LastName",
            Username = "Username",
            Email = "mail@mail.com",
            Password = "aA123456!"
        };

        using var client = Fixture.Factory.CreateClient();

        // Act
        using var response = await client.PostAsJsonAsync(
            _url,
            userRegisterDto);

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        Assert.NotNull(body);
        Assert.Equal("Error interno del servidor", body.Title);
        Assert.Equal("No fue posible completar el registro.", body.Detail);

        await using (var scope = Fixture.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var userExists = await context.Users
                .AnyAsync(u => u.Username == userRegisterDto.Username);
            Assert.False(userExists);
        }
    }
}

public record RegisterResponse(string Message);
