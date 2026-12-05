using Api.Configuration;
using Api.Dtos;
using Api.Services;
using Core.Authorization;
using Core.Entities;
using Core.Interfaces;
using Core.Results;
using Infrastructure.UnitOfWork;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Moq;
using System.Linq.Expressions;

namespace ApiTienda.UnitTests.Services;

public class UserServiceTests
{
    [Fact]
    public async Task RegisterAsync_WhenUsernameAlreadyExists_ReturnsUsernameAlreadyExists()
    {
        // Arrange
        var user = new User {
            Name = "name",
            LastName = "lastname",
            Username = "username",
            Email = "email"
        };
        var userRegisterDto = new UserRegisterDto {
            Name = user.Name,
            LastName = user.LastName,
            Username = user.Username,
            Email = user.Email,
            Password = "aA123456!"
        };
        var jwtSettings = new JwtSettings
        {
            Issuer = "issuer",
            Audience = "audience",
            AccessTokenExpirationMinutes = 10,
            RefreshTokenExpirationDays = 10,
            SecretKey = "9876543210987654321098765432109876543210"
        };

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync(user);

        var jwtSettingsOptions = Options.Create(jwtSettings);
        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var tokenHasherMock = new Mock<IRefreshTokenHasher>();

        var userService = new UserService(
            unitOfWorkMock.Object, 
            jwtSettingsOptions, 
            passwordHasherMock.Object, 
            tokenHasherMock.Object);

        // Act
        var result = await userService.RegisterAsync(userRegisterDto);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Equal(RegisterError.UsernameAlreadyExists, result.Error);
        userRepositoryMock.Verify(
            repository => repository.GetByUsernameAsync(
                userRegisterDto.Username,
                It.IsAny<bool>()),
            Times.Once);
        unitOfWorkMock.Verify(uow => uow.SaveAsync(), Times.Never);
    }

    [Fact]
    public async Task RegisterAsync_WhenDefaultRoleNotExists_ReturnsDefaultRoleNotFound()
    {
        // Arrange
        var userRegisterDto = new UserRegisterDto
        {
            Name = "name",
            LastName = "lastname",
            Username = "username",
            Email = "email",
            Password = "aA123456!"
        };
        var jwtSettings = new JwtSettings
        {
            Issuer = "issuer",
            Audience = "audience",
            AccessTokenExpirationMinutes = 10,
            RefreshTokenExpirationDays = 10,
            SecretKey = "9876543210987654321098765432109876543210"
        };

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var roleRepositoryMock = new Mock<IRoleRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync((User?)null);

        unitOfWorkMock
            .Setup(uow => uow.Roles)
            .Returns(roleRepositoryMock.Object);
        roleRepositoryMock
            .Setup(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(), 
                It.IsAny<bool>()))
            .ReturnsAsync(new List<Role>());

        var jwtSettingsOptions = Options.Create(jwtSettings);
        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var tokenHasherMock = new Mock<IRefreshTokenHasher>();

        var userService = new UserService(
            unitOfWorkMock.Object,
            jwtSettingsOptions,
            passwordHasherMock.Object,
            tokenHasherMock.Object);

        // Act
        var result = await userService.RegisterAsync(userRegisterDto);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Equal(RegisterError.DefaultRoleNotFound, result.Error);
        userRepositoryMock.Verify(
            repository => repository.GetByUsernameAsync(
                userRegisterDto.Username,
                It.IsAny<bool>()),
            Times.Once);
        roleRepositoryMock.Verify(
            roleRepository => roleRepository.FindAsync(
                r => r.Name == AppRoles.DefaultRole.ToString(), 
                It.IsAny<bool>()), 
            Times.Once);
        unitOfWorkMock.Verify(uow => uow.SaveAsync(), Times.Never);
    }

    [Fact]
    public async Task RegisterAsync_WhenRegistrationIsComplete_ReturnsSucceeded()
    {
        // Arrange
        var user = new User
        {
            Name = "name",
            LastName = "lastname",
            Username = "username",
            Email = "email"
        };
        var userRegisterDto = new UserRegisterDto
        {
            Name = user.Name,
            LastName = user.LastName,
            Username = user.Username,
            Email = user.Email,
            Password = "aA123456!"
        };
        var defaultRole = new Role {
            Id = 1,
            Name = AppRoles.DefaultRole.ToString()
        };
        var hashedPassword = "hashed-password";
        var affectedRows = 1;

        User? capturedUser = null;

        var jwtSettings = new JwtSettings
        {
            Issuer = "issuer",
            Audience = "audience",
            AccessTokenExpirationMinutes = 10,
            RefreshTokenExpirationDays = 10,
            SecretKey = "9876543210987654321098765432109876543210"
        };

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var roleRepositoryMock = new Mock<IRoleRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync((User?)null);
        userRepositoryMock
            .Setup(userRepository => userRepository.Add(
                It.IsAny<User>()))
            .Callback<User>(user => capturedUser = user);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync())
            .ReturnsAsync(affectedRows);

        unitOfWorkMock
            .Setup(uow => uow.Roles)
            .Returns(roleRepositoryMock.Object);
        roleRepositoryMock
            .Setup(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(), 
                It.IsAny<bool>()))
            .ReturnsAsync(new List<Role> { defaultRole });

        var jwtSettingsOptions = Options.Create(jwtSettings);
        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var tokenHasherMock = new Mock<IRefreshTokenHasher>();

        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(), It.IsAny<string>()))
            .Returns(hashedPassword);

        var userService = new UserService(
            unitOfWorkMock.Object,
            jwtSettingsOptions,
            passwordHasherMock.Object,
            tokenHasherMock.Object);

        // Act
        var result = await userService.RegisterAsync(userRegisterDto);

        // Assert
        Assert.True(result.Succeeded);
        Assert.Equal(RegisterError.None, result.Error);
        userRepositoryMock.Verify(
            userRepository => userRepository.GetByUsernameAsync(
                userRegisterDto.Username,
                It.IsAny<bool>()),
            Times.Once);
        roleRepositoryMock.Verify(
            roleRepository => roleRepository.FindAsync(
                r => r.Name == AppRoles.DefaultRole.ToString(),
                It.IsAny<bool>()),
            Times.Once);
        userRepositoryMock.Verify(
            repository => repository.Add(It.IsAny<User>()),
            Times.Once);
        Assert.NotNull(capturedUser);
        Assert.Equal(user.Name, capturedUser.Name);
        Assert.Equal(user.LastName, capturedUser.LastName);
        Assert.Equal(user.Username, capturedUser.Username);
        Assert.Equal(user.Email, capturedUser.Email);
        Assert.Equal(hashedPassword, capturedUser.PasswordHash);
        Assert.Contains(capturedUser.UserRoles, userRole => userRole.RoleId == defaultRole.Id);
        unitOfWorkMock.Verify(uow => uow.SaveAsync(), Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_WhenSaveReturnsZero_ReturnsPersistenceError()
    {
        // Arrange
        var user = new User
        {
            Name = "name",
            LastName = "lastname",
            Username = "username",
            Email = "email"
        };
        var userRegisterDto = new UserRegisterDto
        {
            Name = user.Name,
            LastName = user.LastName,
            Username = user.Username,
            Email = user.Email,
            Password = "aA123456!"
        };
        var defaultRole = new Role
        {
            Id = 1,
            Name = AppRoles.DefaultRole.ToString()
        };
        var hashedPassword = "hashed-password";
        var affectedRows = 0;

        User? capturedUser = null;

        var jwtSettings = new JwtSettings
        {
            Issuer = "issuer",
            Audience = "audience",
            AccessTokenExpirationMinutes = 10,
            RefreshTokenExpirationDays = 10,
            SecretKey = "9876543210987654321098765432109876543210"
        };

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var roleRepositoryMock = new Mock<IRoleRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync((User?)null);
        userRepositoryMock
            .Setup(userRepository => userRepository.Add(
                It.IsAny<User>()))
            .Callback<User>(user => capturedUser = user);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync())
            .ReturnsAsync(affectedRows);

        unitOfWorkMock
            .Setup(uow => uow.Roles)
            .Returns(roleRepositoryMock.Object);
        roleRepositoryMock
            .Setup(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(),
                It.IsAny<bool>()))
            .ReturnsAsync(new List<Role> { defaultRole });

        var jwtSettingsOptions = Options.Create(jwtSettings);
        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var tokenHasherMock = new Mock<IRefreshTokenHasher>();

        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(), It.IsAny<string>()))
            .Returns(hashedPassword);

        var userService = new UserService(
            unitOfWorkMock.Object,
            jwtSettingsOptions,
            passwordHasherMock.Object,
            tokenHasherMock.Object);

        // Act
        var result = await userService.RegisterAsync(userRegisterDto);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Equal(RegisterError.PersistenceError, result.Error);
        userRepositoryMock.Verify(
            repository => repository.Add(It.IsAny<User>()),
            Times.Once);
        unitOfWorkMock.Verify(uow => uow.SaveAsync(), Times.Once);
    }
}