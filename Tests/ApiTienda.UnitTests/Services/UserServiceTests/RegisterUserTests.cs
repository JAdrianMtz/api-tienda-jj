using Api.Dtos;
using ApiTienda.UnitTests.Services.UserServiceTests.Helpers;
using Core.Authorization;
using Core.Entities;
using Core.Errors;
using Core.Results;
using Core.Results.UserErrors;
using Moq;
using System.Linq.Expressions;

namespace ApiTienda.UnitTests.Services.UserServiceTests;

public class RegisterUserTests
{
    [Fact]
    public async Task RegisterAsync_WhenUsernameAlreadyExists_ReturnsUsernameAlreadyExists()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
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

        var context = new UserServiceTestContext();

        context.UserRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(user);

        // Act
        var result = await context.UserService
            .RegisterAsync(userRegisterDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RegisterUserError, User>.Failure>(result);
        Assert.Equal(RegisterUserError.UsernameAlreadyExists, failure.Error);
        context.UserRepositoryMock
            .Verify(repository => repository.GetByUsernameAsync(
                userRegisterDto.Username,
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        context.RoleRepositoryMock
            .Verify(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(),
                cancellationToken,
                It.IsAny<bool>()),
            Times.Never);
        context.PasswordHasherMock
            .Verify(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(),
                It.IsAny<string>()),
            Times.Never);
        context.UnitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Never);
    }

    [Fact]
    public async Task RegisterAsync_WhenDefaultRoleDoesNotExist_ReturnsDefaultRoleNotFound()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var userRegisterDto = new UserRegisterDto
        {
            Name = "name",
            LastName = "lastname",
            Username = "username",
            Email = "email",
            Password = "aA123456!"
        };

        var context = new UserServiceTestContext();

        context.UserRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((User?)null);

        context.RoleRepositoryMock
            .Setup(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(new List<Role>());

        // Act
        var result = await context.UserService
            .RegisterAsync(userRegisterDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RegisterUserError, User>.Failure>(result);
        Assert.Equal(RegisterUserError.DefaultRoleNotFound, failure.Error);
        context.UserRepositoryMock
            .Verify(repository => repository.GetByUsernameAsync(
                userRegisterDto.Username,
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        context.RoleRepositoryMock
            .Verify(roleRepository => roleRepository.FindAsync(
                r => r.Name == AppRoles.DefaultRole.ToString(),
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        context.PasswordHasherMock
            .Verify(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(),
                It.IsAny<string>()),
            Times.Never);
        context.UnitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Never);
    }

    [Fact]
    public async Task RegisterAsync_WhenSaveSucceeds_ReturnsUser()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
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
        var affectedRows = 1;

        User? capturedUser = null;

        var context = new UserServiceTestContext();

        context.UserRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((User?)null);
        context.UserRepositoryMock
            .Setup(userRepository => userRepository.Add(
                It.IsAny<User>()))
            .Callback<User>(user => capturedUser = user);
        
        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        context.RoleRepositoryMock
            .Setup(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(new List<Role> { defaultRole });

        context.PasswordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(),
                It.IsAny<string>()))
            .Returns(hashedPassword);

        // Act
        var result = await context.UserService
            .RegisterAsync(userRegisterDto, cancellationToken);

        // Assert
        var success = Assert.IsType<OperationResult<RegisterUserError, User>.Success>(result);
        Assert.NotNull(success.Value);
        Assert.Equal(user.Name, success.Value.Name);
        Assert.Equal(user.LastName, success.Value.LastName);
        Assert.Equal(user.Username, success.Value.Username);
        Assert.Equal(user.Email, success.Value.Email);
        Assert.Equal(hashedPassword, success.Value.PasswordHash);
        Assert.Contains(success.Value.UserRoles, userRole => userRole.RoleId == defaultRole.Id);
        context.UserRepositoryMock
            .Verify(userRepository => userRepository.GetByUsernameAsync(
                userRegisterDto.Username,
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        context.RoleRepositoryMock
            .Verify(roleRepository => roleRepository.FindAsync(
                r => r.Name == AppRoles.DefaultRole.ToString(),
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        context.PasswordHasherMock
            .Verify(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(),
                userRegisterDto.Password),
            Times.Once);
        context.UserRepositoryMock
            .Verify(repository => repository.Add(It.IsAny<User>()),
            Times.Once);
        Assert.NotNull(capturedUser);
        Assert.Same(capturedUser, success.Value);
        context.UnitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_WhenSaveReturnsZero_ReturnsPersistenceError()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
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

        var context = new UserServiceTestContext();

        context.UserRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((User?)null);
        context.UserRepositoryMock
            .Setup(userRepository => userRepository.Add(
                It.IsAny<User>()))
            .Callback<User>(user => capturedUser = user);

        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        context.RoleRepositoryMock
            .Setup(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(new List<Role> { defaultRole });

        context.PasswordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(), It.IsAny<string>()))
            .Returns(hashedPassword);

        // Act
        var result = await context.UserService
            .RegisterAsync(userRegisterDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RegisterUserError, User>.Failure>(result);
        Assert.Equal(RegisterUserError.PersistenceError, failure.Error);
        context.UserRepositoryMock
            .Verify(repository => repository.Add(
                It.IsAny<User>()),
            Times.Once);
        Assert.NotNull(capturedUser);
        context.UnitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_WhenSaveReturnsUniqueConstraintViolation_ReturnsUsernameAlreadyExists()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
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
        var persistenceError = PersistenceError.UniqueConstraintViolation;

        User? capturedUser = null;

        var context = new UserServiceTestContext();

        context.UserRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((User?)null);
        context.UserRepositoryMock
            .Setup(userRepository => userRepository.Add(
                It.IsAny<User>()))
            .Callback<User>(user => capturedUser = user);

        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(persistenceError);

        context.RoleRepositoryMock
            .Setup(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(new List<Role> { defaultRole });

        context.PasswordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(), It.IsAny<string>()))
            .Returns(hashedPassword);

        // Act
        var result = await context.UserService
            .RegisterAsync(userRegisterDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RegisterUserError, User>.Failure>(result);
        Assert.Equal(RegisterUserError.UsernameAlreadyExists, failure.Error);
        context.UserRepositoryMock
            .Verify(repository => repository.Add(
                It.IsAny<User>()),
            Times.Once);
        Assert.NotNull(capturedUser);
        context.UnitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_WhenSaveReturnsConcurrencyConflict_ReturnsPersistenceError()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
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
        var persistenceError = PersistenceError.ConcurrencyConflict;

        User? capturedUser = null;

        var context = new UserServiceTestContext();

        context.UserRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((User?)null);
        context.UserRepositoryMock
            .Setup(userRepository => userRepository.Add(
                It.IsAny<User>()))
            .Callback<User>(user => capturedUser = user);

        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(persistenceError);

        context.RoleRepositoryMock
            .Setup(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(new List<Role> { defaultRole });

        context.PasswordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(), It.IsAny<string>()))
            .Returns(hashedPassword);

        // Act
        var result = await context.UserService
            .RegisterAsync(userRegisterDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RegisterUserError, User>.Failure>(result);
        Assert.Equal(RegisterUserError.PersistenceError, failure.Error);
        context.UserRepositoryMock
            .Verify(repository => repository.Add(
                It.IsAny<User>()),
            Times.Once);
        Assert.NotNull(capturedUser);
        context.UnitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_WhenSaveReturnsDatabaseError_ReturnsPersistenceError()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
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
        var persistenceError = PersistenceError.DatabaseError;

        User? capturedUser = null;

        var context = new UserServiceTestContext();

        context.UserRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((User?)null);
        context.UserRepositoryMock
            .Setup(userRepository => userRepository.Add(
                It.IsAny<User>()))
            .Callback<User>(user => capturedUser = user);

        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(persistenceError);

        context.RoleRepositoryMock
            .Setup(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(new List<Role> { defaultRole });

        context.PasswordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(), It.IsAny<string>()))
            .Returns(hashedPassword);

        // Act
        var result = await context.UserService
            .RegisterAsync(userRegisterDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RegisterUserError, User>.Failure>(result);
        Assert.Equal(RegisterUserError.PersistenceError, failure.Error);
        context.UserRepositoryMock
            .Verify(repository => repository.Add(
                It.IsAny<User>()),
            Times.Once);
        Assert.NotNull(capturedUser);
        context.UnitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }
}
