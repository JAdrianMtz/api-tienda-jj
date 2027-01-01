using Api.Dtos;
using Core.Authorization;
using Core.Entities;

namespace ApiTienda.UnitTests.Helpers;

public static class UserServiceTestDataFactory
{
    public static User CreateUser(
        int id = 1,
        string name = "name",
        string lastName = "lastname",
        string username = "username",
        string email = "email",
        string passwordHash = "password-hash")
    {
        return new User
        {
            Id = id,
            Name = name,
            LastName = lastName,
            Username = username,
            Email = email,
            PasswordHash = passwordHash
        };
    }

    public static Role CreateRole(
        int id = 1,
        string? name = null)
    {
        return new Role
        {
            Id = id,
            Name = name ?? AppRoles.DefaultRole.ToString()
        };
    }

    public static UserRegisterDto CreateUserRegisterDto(
        string name = "name",
        string lastName = "lastname",
        string username = "username",
        string email = "email",
        string password = "aA123456!")
    {
        return new UserRegisterDto
        {
            Name = name,
            LastName = lastName,
            Username = username,
            Email = email,
            Password = password
        };
    }

    public static UserLoginDto CreateUserLoginDto(
        string username = "username",
        string password = "password")
    {
        return new UserLoginDto
        {
            Username = username,
            Password = password
        };
    }
}
