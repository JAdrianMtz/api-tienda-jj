using Api.Dtos;
using Api.Services;
using Core.Authorization;
using Core.Entities;
using Core.Errors;
using Core.Interfaces;
using Core.Results;
using Core.Results.UserErrors;
using Microsoft.AspNetCore.Identity;
using Moq;
using System.Linq.Expressions;

namespace ApiTienda.UnitTests.Services;

public class UserServiceTests
{
    [Fact]
    public async Task RegisterAsync_WhenUsernameAlreadyExists_ReturnsUsernameAlreadyExists()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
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

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var roleRepositoryMock = new Mock<IRoleRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(user);

        unitOfWorkMock
            .Setup(uow => uow.Roles)
            .Returns(roleRepositoryMock.Object);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.RegisterAsync(userRegisterDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RegisterUserError, User>.Failure>(result);
        Assert.Equal(RegisterUserError.UsernameAlreadyExists, failure.Error);
        userRepositoryMock
            .Verify(repository => repository.GetByUsernameAsync(
                userRegisterDto.Username,
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        roleRepositoryMock
            .Verify(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(),
                cancellationToken,
                It.IsAny<bool>()),
            Times.Never);
        passwordHasherMock
            .Verify(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(),
                It.IsAny<string>()),
            Times.Never);
        unitOfWorkMock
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

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var roleRepositoryMock = new Mock<IRoleRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((User?)null);

        unitOfWorkMock
            .Setup(uow => uow.Roles)
            .Returns(roleRepositoryMock.Object);
        roleRepositoryMock
            .Setup(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(new List<Role>());

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.RegisterAsync(userRegisterDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RegisterUserError, User>.Failure>(result);
        Assert.Equal(RegisterUserError.DefaultRoleNotFound, failure.Error);
        userRepositoryMock
            .Verify(repository => repository.GetByUsernameAsync(
                userRegisterDto.Username,
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        roleRepositoryMock
            .Verify(roleRepository => roleRepository.FindAsync(
                r => r.Name == AppRoles.DefaultRole.ToString(),
                cancellationToken,
                It.IsAny<bool>()), 
            Times.Once);
        passwordHasherMock
            .Verify(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(),
                It.IsAny<string>()),
            Times.Never);
        unitOfWorkMock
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
        var defaultRole = new Role {
            Id = 1,
            Name = AppRoles.DefaultRole.ToString()
        };
        var hashedPassword = "hashed-password";
        var affectedRows = 1;

        User? capturedUser = null;

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var roleRepositoryMock = new Mock<IRoleRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((User?)null);
        userRepositoryMock
            .Setup(userRepository => userRepository.Add(
                It.IsAny<User>()))
            .Callback<User>(user => capturedUser = user);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        unitOfWorkMock
            .Setup(uow => uow.Roles)
            .Returns(roleRepositoryMock.Object);
        roleRepositoryMock
            .Setup(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(new List<Role> { defaultRole });

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(),
                It.IsAny<string>()))
            .Returns(hashedPassword);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.RegisterAsync(userRegisterDto, cancellationToken);

        // Assert
        var success = Assert.IsType<OperationResult<RegisterUserError, User>.Success>(result);
        Assert.NotNull(success.Value);
        Assert.Equal(user.Name, success.Value.Name);
        Assert.Equal(user.LastName, success.Value.LastName);
        Assert.Equal(user.Username, success.Value.Username);
        Assert.Equal(user.Email, success.Value.Email);
        Assert.Equal(hashedPassword, success.Value.PasswordHash);
        Assert.Contains(success.Value.UserRoles, userRole => userRole.RoleId == defaultRole.Id);
        userRepositoryMock
            .Verify(userRepository => userRepository.GetByUsernameAsync(
                userRegisterDto.Username,
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        roleRepositoryMock
            .Verify(roleRepository => roleRepository.FindAsync(
                r => r.Name == AppRoles.DefaultRole.ToString(),
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        passwordHasherMock
            .Verify(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(),
                userRegisterDto.Password),
            Times.Once);
        userRepositoryMock
            .Verify(repository => repository.Add(It.IsAny<User>()),
            Times.Once);
        Assert.NotNull(capturedUser);
        Assert.Same(capturedUser, success.Value);
        unitOfWorkMock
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

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var roleRepositoryMock = new Mock<IRoleRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((User?)null);
        userRepositoryMock
            .Setup(userRepository => userRepository.Add(
                It.IsAny<User>()))
            .Callback<User>(user => capturedUser = user);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        unitOfWorkMock
            .Setup(uow => uow.Roles)
            .Returns(roleRepositoryMock.Object);
        roleRepositoryMock
            .Setup(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(new List<Role> { defaultRole });

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(), It.IsAny<string>()))
            .Returns(hashedPassword);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.RegisterAsync(userRegisterDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RegisterUserError, User>.Failure>(result);
        Assert.Equal(RegisterUserError.PersistenceError, failure.Error);
        userRepositoryMock
            .Verify(repository => repository.Add(
                It.IsAny<User>()),
            Times.Once);
        Assert.NotNull(capturedUser);
        unitOfWorkMock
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

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var roleRepositoryMock = new Mock<IRoleRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((User?)null);
        userRepositoryMock
            .Setup(userRepository => userRepository.Add(
                It.IsAny<User>()))
            .Callback<User>(user => capturedUser = user);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(persistenceError);

        unitOfWorkMock
            .Setup(uow => uow.Roles)
            .Returns(roleRepositoryMock.Object);
        roleRepositoryMock
            .Setup(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(new List<Role> { defaultRole });

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(), It.IsAny<string>()))
            .Returns(hashedPassword);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.RegisterAsync(userRegisterDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RegisterUserError, User>.Failure>(result);
        Assert.Equal(RegisterUserError.UsernameAlreadyExists, failure.Error);
        userRepositoryMock
            .Verify(repository => repository.Add(
                It.IsAny<User>()),
            Times.Once);
        Assert.NotNull(capturedUser);
        unitOfWorkMock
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

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var roleRepositoryMock = new Mock<IRoleRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((User?)null);
        userRepositoryMock
            .Setup(userRepository => userRepository.Add(
                It.IsAny<User>()))
            .Callback<User>(user => capturedUser = user);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(persistenceError);

        unitOfWorkMock
            .Setup(uow => uow.Roles)
            .Returns(roleRepositoryMock.Object);
        roleRepositoryMock
            .Setup(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(new List<Role> { defaultRole });

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(), It.IsAny<string>()))
            .Returns(hashedPassword);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.RegisterAsync(userRegisterDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RegisterUserError, User>.Failure>(result);
        Assert.Equal(RegisterUserError.PersistenceError, failure.Error);
        userRepositoryMock
            .Verify(repository => repository.Add(
                It.IsAny<User>()),
            Times.Once);
        Assert.NotNull(capturedUser);
        unitOfWorkMock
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

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var roleRepositoryMock = new Mock<IRoleRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((User?)null);
        userRepositoryMock
            .Setup(userRepository => userRepository.Add(
                It.IsAny<User>()))
            .Callback<User>(user => capturedUser = user);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(persistenceError);

        unitOfWorkMock
            .Setup(uow => uow.Roles)
            .Returns(roleRepositoryMock.Object);
        roleRepositoryMock
            .Setup(roleRepository => roleRepository.FindAsync(
                It.IsAny<Expression<Func<Role, bool>>>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(new List<Role> { defaultRole });

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(), It.IsAny<string>()))
            .Returns(hashedPassword);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.RegisterAsync(userRegisterDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RegisterUserError, User>.Failure>(result);
        Assert.Equal(RegisterUserError.PersistenceError, failure.Error);
        userRepositoryMock
            .Verify(repository => repository.Add(
                It.IsAny<User>()),
            Times.Once);
        Assert.NotNull(capturedUser);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    /*----------------------------------------------------------*/

    [Fact]
    public async Task LoginAsync_WhenUserDoesNotExist_ReturnsInvalidCredentials()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var userLoginDto = new UserLoginDto 
        {
            Username = "username",
            Password = "password"
        };

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((User?)null);

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.LoginAsync(userLoginDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<LoginUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(LoginUserError.InvalidCredentials, failure.Error);
        userRepositoryMock
            .Verify(userRepository => userRepository.GetByUsernameAsync(
                userLoginDto.Username,
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        passwordHasherMock
            .Verify(passwordHasher => passwordHasher.VerifyHashedPassword(
                It.IsAny<User>(),
                It.IsAny<string>(),
                It.IsAny<string>()),
            Times.Never);
        accessTokenServiceMock
            .Verify(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()),
            Times.Never);
        refreshTokenServiceMock
            .Verify(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()),
            Times.Never);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Never);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Never);
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordIsIncorrect_ReturnsInvalidCredentials()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var userLoginDto = new UserLoginDto
        {
            Username = "username",
            Password = "password"
        };
        var user = new User
        {
            Id = 1,
            Name = "name",
            LastName = "lastname",
            Username = "username",
            Email = "email",
            PasswordHash = "password-hash"
        };

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(user);

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.VerifyHashedPassword(
                It.IsAny<User>(),
                It.IsAny<string>(),
                It.IsAny<string>()))
            .Returns(PasswordVerificationResult.Failed);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.LoginAsync(userLoginDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<LoginUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(LoginUserError.InvalidCredentials, failure.Error);
        userRepositoryMock
            .Verify(userRepository => userRepository.GetByUsernameAsync(
                userLoginDto.Username,
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        passwordHasherMock
            .Verify(passwordHasher => passwordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                userLoginDto.Password),
            Times.Once);
        accessTokenServiceMock
            .Verify(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()),
            Times.Never);
        refreshTokenServiceMock
            .Verify(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()),
            Times.Never);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Never);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Never);
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordRehashIsNeededAndSaveSucceeds_UpdatesPasswordHashAndReturnsLoginResponseDto()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var userLoginDto = new UserLoginDto
        {
            Username = "username",
            Password = "password"
        };
        var oldPasswordHash = "old-password-hash";
        var newPasswordHash = "new-password-hash";
        var user = new User
        {
            Id = 1,
            Name = "name",
            LastName = "lastname",
            Username = "username",
            Email = "email",
            PasswordHash = oldPasswordHash
        };
        var nowUtc = DateTime.UtcNow;
        var expiration = nowUtc.AddDays(1);
        var accessToken = "access-token";
        var plainRefreshToken = "plain-refresh-token";
        var refreshTokenHash = "refresh-token-hash";
        var refreshToken = new RefreshToken 
        {
            UserId = user.Id,
            TokenHash = refreshTokenHash,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = expiration
        };
        var loginResponseDto = new LoginResponseDto 
        {
            AccessToken = accessToken,
            ExpiresAtUtc = expiration,
            RefreshToken = plainRefreshToken,
            RefreshTokenExpiresAtUtc = expiration
        };
        RefreshToken? capturedRefreshToken = null;
        var affectedRows = 1;

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(user);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.VerifyHashedPassword(
                It.IsAny<User>(),
                It.IsAny<string>(),
                It.IsAny<string>()))
            .Returns(PasswordVerificationResult.SuccessRehashNeeded);
        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(),
                It.IsAny<string>()))
            .Returns(newPasswordHash);
        accessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));
        refreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((refreshToken, plainRefreshToken));

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.LoginAsync(userLoginDto, cancellationToken);

        // Assert
        var success = Assert.IsType<OperationResult<LoginUserError, LoginResponseDto>.Success>(result);
        Assert.NotNull(success.Value);
        Assert.Equivalent(loginResponseDto, success.Value);
        userRepositoryMock
            .Verify(userRepository => userRepository.GetByUsernameAsync(
                userLoginDto.Username,
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        passwordHasherMock
            .Verify(passwordHasher => passwordHasher.VerifyHashedPassword(
                user,
                oldPasswordHash,
                userLoginDto.Password),
            Times.Once);
        passwordHasherMock
            .Verify(passwordHasher => passwordHasher.HashPassword(
                user,
                userLoginDto.Password),
            Times.Once);
        Assert.Equal(newPasswordHash, user.PasswordHash);
        accessTokenServiceMock
            .Verify(accessTokenService => accessTokenService.Build(
                user),
            Times.Once);
        refreshTokenServiceMock
            .Verify(refreshTokenService => refreshTokenService.Create(
                user.Id),
            Times.Once);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.Same(refreshToken, capturedRefreshToken);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordRehashIsNeededAndSaveReturnsZero_ReturnPersistenceError()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var userLoginDto = new UserLoginDto
        {
            Username = "username",
            Password = "password"
        };
        var oldPasswordHash = "old-password-hash";
        var newPasswordHash = "new-password-hash";
        var user = new User
        {
            Id = 1,
            Name = "name",
            LastName = "lastname",
            Username = "username",
            Email = "email",
            PasswordHash = oldPasswordHash
        };
        var nowUtc = DateTime.UtcNow;
        var expiration = nowUtc.AddDays(1);
        var accessToken = "access-token";
        var plainRefreshToken = "plain-refresh-token";
        var refreshTokenHash = "refresh-token-hash";
        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshTokenHash,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = expiration
        };
        var loginResponseDto = new LoginResponseDto
        {
            AccessToken = accessToken,
            ExpiresAtUtc = expiration,
            RefreshToken = plainRefreshToken,
            RefreshTokenExpiresAtUtc = expiration
        };
        RefreshToken? capturedRefreshToken = null;
        var affectedRows = 0;

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(user);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.VerifyHashedPassword(
                It.IsAny<User>(),
                It.IsAny<string>(),
                It.IsAny<string>()))
            .Returns(PasswordVerificationResult.SuccessRehashNeeded);
        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(),
                It.IsAny<string>()))
            .Returns(newPasswordHash);
        accessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));
        refreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((refreshToken, plainRefreshToken));

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.LoginAsync(userLoginDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<LoginUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(LoginUserError.PersistenceError, failure.Error);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.NotNull(capturedRefreshToken);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordRehashIsNeededAndSaveFails_ReturnPersistenceError()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var userLoginDto = new UserLoginDto
        {
            Username = "username",
            Password = "password"
        };
        var oldPasswordHash = "old-password-hash";
        var newPasswordHash = "new-password-hash";
        var user = new User
        {
            Id = 1,
            Name = "name",
            LastName = "lastname",
            Username = "username",
            Email = "email",
            PasswordHash = oldPasswordHash
        };
        var nowUtc = DateTime.UtcNow;
        var expiration = nowUtc.AddDays(1);
        var accessToken = "access-token";
        var plainRefreshToken = "plain-refresh-token";
        var refreshTokenHash = "refresh-token-hash";
        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshTokenHash,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = expiration
        };
        var loginResponseDto = new LoginResponseDto
        {
            AccessToken = accessToken,
            ExpiresAtUtc = expiration,
            RefreshToken = plainRefreshToken,
            RefreshTokenExpiresAtUtc = expiration
        };
        RefreshToken? capturedRefreshToken = null;
        var persistenceError = PersistenceError.DatabaseError;

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(user);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(persistenceError);

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.VerifyHashedPassword(
                It.IsAny<User>(),
                It.IsAny<string>(),
                It.IsAny<string>()))
            .Returns(PasswordVerificationResult.SuccessRehashNeeded);
        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(),
                It.IsAny<string>()))
            .Returns(newPasswordHash);
        accessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));
        refreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((refreshToken, plainRefreshToken));

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.LoginAsync(userLoginDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<LoginUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(LoginUserError.PersistenceError, failure.Error);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.NotNull(capturedRefreshToken);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordIsValidAndSaveSucceeds_ReturnsLoginResponseDto()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var userLoginDto = new UserLoginDto
        {
            Username = "username",
            Password = "password"
        };
        var passwordHash = "password-hash";
        var user = new User
        {
            Id = 1,
            Name = "name",
            LastName = "lastname",
            Username = "username",
            Email = "email",
            PasswordHash = passwordHash
        };
        var nowUtc = DateTime.UtcNow;
        var expiration = nowUtc.AddDays(1);
        var accessToken = "access-token";
        var plainRefreshToken = "plain-refresh-token";
        var refreshTokenHash = "refresh-token-hash";
        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshTokenHash,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = expiration
        };
        var loginResponseDto = new LoginResponseDto
        {
            AccessToken = accessToken,
            ExpiresAtUtc = expiration,
            RefreshToken = plainRefreshToken,
            RefreshTokenExpiresAtUtc = expiration
        };
        RefreshToken? capturedRefreshToken = null;
        var affectedRows = 1;

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(user);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.VerifyHashedPassword(
                It.IsAny<User>(),
                It.IsAny<string>(),
                It.IsAny<string>()))
            .Returns(PasswordVerificationResult.Success);
        accessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));
        refreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((refreshToken, plainRefreshToken));

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.LoginAsync(userLoginDto, cancellationToken);

        // Assert
        var success = Assert.IsType<OperationResult<LoginUserError, LoginResponseDto>.Success>(result);
        Assert.NotNull(success.Value);
        Assert.Equivalent(loginResponseDto, success.Value);
        userRepositoryMock
            .Verify(userRepository => userRepository.GetByUsernameAsync(
                userLoginDto.Username,
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        passwordHasherMock
            .Verify(passwordHasher => passwordHasher.VerifyHashedPassword(
                user,
                passwordHash,
                userLoginDto.Password),
            Times.Once);
        passwordHasherMock
            .Verify(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(),
                It.IsAny<string>()),
            Times.Never);
        Assert.Equal(passwordHash, user.PasswordHash);
        accessTokenServiceMock
            .Verify(accessTokenService => accessTokenService.Build(
                user),
            Times.Once);
        refreshTokenServiceMock
            .Verify(refreshTokenService => refreshTokenService.Create(
                user.Id),
            Times.Once);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.Same(refreshToken, capturedRefreshToken);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordIsValidAndSaveReturnsZero_ReturnsPersistenceError()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var userLoginDto = new UserLoginDto
        {
            Username = "username",
            Password = "password"
        };
        var passwordHash = "password-hash";
        var user = new User
        {
            Id = 1,
            Name = "name",
            LastName = "lastname",
            Username = "username",
            Email = "email",
            PasswordHash = passwordHash
        };
        var nowUtc = DateTime.UtcNow;
        var expiration = nowUtc.AddDays(1);
        var accessToken = "access-token";
        var plainRefreshToken = "plain-refresh-token";
        var refreshTokenHash = "refresh-token-hash";
        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshTokenHash,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = expiration
        };
        var loginResponseDto = new LoginResponseDto
        {
            AccessToken = accessToken,
            ExpiresAtUtc = expiration,
            RefreshToken = plainRefreshToken,
            RefreshTokenExpiresAtUtc = expiration
        };
        RefreshToken? capturedRefreshToken = null;
        var affectedRows = 0;

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(user);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.VerifyHashedPassword(
                It.IsAny<User>(),
                It.IsAny<string>(),
                It.IsAny<string>()))
            .Returns(PasswordVerificationResult.Success);
        accessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));
        refreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((refreshToken, plainRefreshToken));

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.LoginAsync(userLoginDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<LoginUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(LoginUserError.PersistenceError, failure.Error);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.NotNull(capturedRefreshToken);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordIsValidAndSaveFails_ReturnsPersistenceError()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var userLoginDto = new UserLoginDto
        {
            Username = "username",
            Password = "password"
        };
        var passwordHash = "password-hash";
        var user = new User
        {
            Id = 1,
            Name = "name",
            LastName = "lastname",
            Username = "username",
            Email = "email",
            PasswordHash = passwordHash
        };
        var nowUtc = DateTime.UtcNow;
        var expiration = nowUtc.AddDays(1);
        var accessToken = "access-token";
        var plainRefreshToken = "plain-refresh-token";
        var refreshTokenHash = "refresh-token-hash";
        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshTokenHash,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = expiration
        };
        var loginResponseDto = new LoginResponseDto
        {
            AccessToken = accessToken,
            ExpiresAtUtc = expiration,
            RefreshToken = plainRefreshToken,
            RefreshTokenExpiresAtUtc = expiration
        };
        RefreshToken? capturedRefreshToken = null;
        var persistenceError = PersistenceError.DatabaseError;

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var userRepositoryMock = new Mock<IUserRepository>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(userRepositoryMock.Object);
        userRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(user);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(persistenceError);

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        passwordHasherMock
            .Setup(passwordHasher => passwordHasher.VerifyHashedPassword(
                It.IsAny<User>(),
                It.IsAny<string>(),
                It.IsAny<string>()))
            .Returns(PasswordVerificationResult.Success);
        accessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));
        refreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((refreshToken, plainRefreshToken));

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.LoginAsync(userLoginDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<LoginUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(LoginUserError.PersistenceError, failure.Error);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.NotNull(capturedRefreshToken);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    /*----------------------------------------------------------*/

    [Fact]
    public async Task RefreshTokenAsync_WhenTokenDoesNotExist_ReturnsInvalidToken()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var cookieToken = "plain-refresh-token";
        var tokenHash = "refresh-token-hash";

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((RefreshToken?)null);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        refreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(tokenHash);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.RefreshTokenAsync(cookieToken, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RefreshTokenUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(RefreshTokenUserError.InvalidToken, failure.Error);
        refreshTokenHasherMock
            .Verify(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                cookieToken),
            Times.Once);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                tokenHash,
                cancellationToken,
                false),
            Times.Once);
        accessTokenServiceMock
            .Verify(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()),
            Times.Never);
        refreshTokenServiceMock
            .Verify(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()),
            Times.Never);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Never);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Never);
    }

    [Fact]
    public async Task RefreshTokenAsync_WhenTokenIsRevoked_ReturnsInvalidToken()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var cookieToken = "plain-refresh-token";
        var tokenHash = "refresh-token-hash";
        var nowUtc = DateTime.UtcNow;
        var expiration = nowUtc.AddDays(1);
        var refreshToken = new RefreshToken 
        {
            TokenHash = tokenHash,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = expiration,
            RevokedAtUtc = nowUtc
        };

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshToken);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        refreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(tokenHash);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.RefreshTokenAsync(cookieToken, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RefreshTokenUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(RefreshTokenUserError.InvalidToken, failure.Error);
        Assert.Equal(nowUtc, refreshToken.RevokedAtUtc);
        refreshTokenHasherMock
            .Verify(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                cookieToken),
            Times.Once);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                tokenHash,
                cancellationToken,
                false),
            Times.Once);
        accessTokenServiceMock
            .Verify(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()),
            Times.Never);
        refreshTokenServiceMock
            .Verify(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()),
            Times.Never);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Never);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Never);
    }

    [Fact]
    public async Task RefreshTokenAsync_WhenTokenIsExpiredAndSaveSucceeds_ReturnsExpiredToken()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var cookieToken = "plain-refresh-token";
        var tokenHash = "refresh-token-hash";
        var yesterdayUtc = DateTime.UtcNow.AddDays(-1);
        var expiration = yesterdayUtc.AddHours(1);
        var refreshToken = new RefreshToken
        {
            TokenHash = tokenHash,
            CreatedAtUtc = yesterdayUtc,
            ExpiresAtUtc = expiration
        };
        var affectedRows = 1;

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshToken);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        refreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(tokenHash);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.RefreshTokenAsync(cookieToken, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RefreshTokenUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(RefreshTokenUserError.ExpiredToken, failure.Error);
        Assert.NotNull(refreshToken.RevokedAtUtc);
        Assert.True(refreshToken.RevokedAtUtc >= yesterdayUtc);
        refreshTokenHasherMock
            .Verify(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                cookieToken),
            Times.Once);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                tokenHash,
                cancellationToken,
                false),
            Times.Once);
        accessTokenServiceMock
            .Verify(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()),
            Times.Never);
        refreshTokenServiceMock
            .Verify(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()),
            Times.Never);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Never);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task RefreshTokenAsync_WhenTokenIsExpiredAndSaveReturnsZero_ReturnsPersistenceError()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var cookieToken = "plain-refresh-token";
        var tokenHash = "refresh-token-hash";
        var yesterdayUtc = DateTime.UtcNow.AddDays(-1);
        var expiration = yesterdayUtc.AddHours(1);
        var refreshToken = new RefreshToken
        {
            TokenHash = tokenHash,
            CreatedAtUtc = yesterdayUtc,
            ExpiresAtUtc = expiration
        };
        var affectedRows = 0;

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshToken);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        refreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(tokenHash);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.RefreshTokenAsync(cookieToken, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RefreshTokenUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(RefreshTokenUserError.PersistenceError, failure.Error);
        Assert.NotNull(refreshToken.RevokedAtUtc);
        Assert.True(refreshToken.RevokedAtUtc >= yesterdayUtc);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Never);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task RefreshTokenAsync_WhenTokenIsExpiredAndSaveFails_ReturnsPersistenceError()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var cookieToken = "plain-refresh-token";
        var tokenHash = "refresh-token-hash";
        var yesterdayUtc = DateTime.UtcNow.AddDays(-1);
        var expiration = yesterdayUtc.AddHours(1);
        var refreshToken = new RefreshToken
        {
            TokenHash = tokenHash,
            CreatedAtUtc = yesterdayUtc,
            ExpiresAtUtc = expiration
        };
        var persistenceError = PersistenceError.DatabaseError;

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshToken);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(persistenceError);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        refreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(tokenHash);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.RefreshTokenAsync(cookieToken, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RefreshTokenUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(RefreshTokenUserError.PersistenceError, failure.Error);
        Assert.NotNull(refreshToken.RevokedAtUtc);
        Assert.True(refreshToken.RevokedAtUtc >= yesterdayUtc);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Never);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task RefreshTokenAsync_WhenTokenIsValidAndSaveSucceeds_ReturnsLoginResponseDto()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var user = new User
        {
            Id = 1,
            Name = "name",
            LastName = "lastname",
            Username = "username",
            Email = "email",
            PasswordHash = "password-hash"
        };

        var cookieToken = "cookie-refresh-token";
        var prevTokenHash = "prev-refresh-token-hash";
        var nowUtc = DateTime.UtcNow;
        var expiration = nowUtc.AddDays(1);
        var refreshTokenDb = new RefreshToken
        {
            Id = 1,
            UserId = user.Id,
            TokenHash = prevTokenHash,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = expiration,
            User = user
        };

        var accessToken = "access-token";
        var plainRefreshToken = "plain-refresh-token";
        var newRefreshTokenHash = "new-refresh-token-hash";
        var newRefreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = newRefreshTokenHash,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = expiration,
            User = user
        };
        var loginResponseDto = new LoginResponseDto
        {
            AccessToken = accessToken,
            ExpiresAtUtc = expiration,
            RefreshToken = plainRefreshToken,
            RefreshTokenExpiresAtUtc = expiration
        };
        RefreshToken? capturedRefreshToken = null;
        var affectedRows = 1;

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshTokenDb);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        accessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));
        refreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((newRefreshToken, plainRefreshToken));
        refreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(prevTokenHash);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.RefreshTokenAsync(cookieToken, cancellationToken);

        // Assert
        var success = Assert.IsType<OperationResult<RefreshTokenUserError, LoginResponseDto>.Success>(result);
        Assert.NotNull(success.Value);
        Assert.NotNull(refreshTokenDb.RevokedAtUtc);
        Assert.True(refreshTokenDb.RevokedAtUtc >= nowUtc);
        Assert.Equivalent(loginResponseDto, success.Value);
        refreshTokenHasherMock
            .Verify(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                cookieToken),
            Times.Once);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                prevTokenHash,
                cancellationToken,
                false),
            Times.Once);
        accessTokenServiceMock
            .Verify(accessTokenService => accessTokenService.Build(
                user),
            Times.Once);
        refreshTokenServiceMock
            .Verify(refreshTokenService => refreshTokenService.Create(
                user.Id),
            Times.Once);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.Same(newRefreshToken, capturedRefreshToken);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task RefreshTokenAsync_WhenTokenIsValidAndSaveReturnsZero_ReturnsPersistenceError()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var user = new User
        {
            Id = 1,
            Name = "name",
            LastName = "lastname",
            Username = "username",
            Email = "email",
            PasswordHash = "password-hash"
        };

        var cookieToken = "cookie-refresh-token";
        var prevTokenHash = "prev-refresh-token-hash";
        var nowUtc = DateTime.UtcNow;
        var expiration = nowUtc.AddDays(1);
        var refreshTokenDb = new RefreshToken
        {
            Id = 1,
            UserId = user.Id,
            TokenHash = prevTokenHash,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = expiration,
            User = user
        };

        var accessToken = "access-token";
        var plainRefreshToken = "plain-refresh-token";
        var newRefreshTokenHash = "new-refresh-token-hash";
        var newRefreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = newRefreshTokenHash,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = expiration,
            User = user
        };
        var loginResponseDto = new LoginResponseDto
        {
            AccessToken = accessToken,
            ExpiresAtUtc = expiration,
            RefreshToken = plainRefreshToken,
            RefreshTokenExpiresAtUtc = expiration
        };
        RefreshToken? capturedRefreshToken = null;
        var affectedRows = 0;

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshTokenDb);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        accessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));
        refreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((newRefreshToken, plainRefreshToken));
        refreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(prevTokenHash);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.RefreshTokenAsync(cookieToken, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RefreshTokenUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(RefreshTokenUserError.PersistenceError, failure.Error);
        Assert.NotNull(refreshTokenDb.RevokedAtUtc);
        Assert.True(refreshTokenDb.RevokedAtUtc >= nowUtc);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.NotNull(capturedRefreshToken);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task RefreshTokenAsync_WhenTokenIsValidAndSaveFails_ReturnsPersistenceError()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var user = new User
        {
            Id = 1,
            Name = "name",
            LastName = "lastname",
            Username = "username",
            Email = "email",
            PasswordHash = "password-hash"
        };

        var cookieToken = "cookie-refresh-token";
        var prevTokenHash = "prev-refresh-token-hash";
        var nowUtc = DateTime.UtcNow;
        var expiration = nowUtc.AddDays(1);
        var refreshTokenDb = new RefreshToken
        {
            Id = 1,
            UserId = user.Id,
            TokenHash = prevTokenHash,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = expiration,
            User = user
        };

        var accessToken = "access-token";
        var plainRefreshToken = "plain-refresh-token";
        var newRefreshTokenHash = "new-refresh-token-hash";
        var newRefreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = newRefreshTokenHash,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = expiration,
            User = user
        };
        var loginResponseDto = new LoginResponseDto
        {
            AccessToken = accessToken,
            ExpiresAtUtc = expiration,
            RefreshToken = plainRefreshToken,
            RefreshTokenExpiresAtUtc = expiration
        };
        RefreshToken? capturedRefreshToken = null;
        var persistenceError = PersistenceError.DatabaseError;

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshTokenDb);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(persistenceError);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        accessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));
        refreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((newRefreshToken, plainRefreshToken));
        refreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(prevTokenHash);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.RefreshTokenAsync(cookieToken, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RefreshTokenUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(RefreshTokenUserError.PersistenceError, failure.Error);
        Assert.NotNull(refreshTokenDb.RevokedAtUtc);
        Assert.True(refreshTokenDb.RevokedAtUtc >= nowUtc);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.NotNull(capturedRefreshToken);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    /*----------------------------------------------------------*/

    [Fact]
    public async Task LogoutAsync_WhenTokenDoesNotExist_ReturnsOk()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var cookieToken = "plain-refresh-token";
        var tokenHash = "refresh-token-hash";

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((RefreshToken?)null);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        refreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(tokenHash);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.LogoutAsync(cookieToken, cancellationToken);

        // Assert
        Assert.IsType<OperationResult<LogoutUserError>.Success>(result);
        refreshTokenHasherMock
            .Verify(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                cookieToken),
            Times.Once);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                tokenHash,
                cancellationToken,
                false),
            Times.Once);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Never);
    }

    [Fact]
    public async Task LogoutAsync_WhenTokenIsRevoked_ReturnsOk()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var cookieToken = "plain-refresh-token";
        var tokenHash = "refresh-token-hash";
        var yesterdayUtc = DateTime.UtcNow.AddDays(-1);
        var expiration = yesterdayUtc.AddHours(1);
        var refreshTokenDb = new RefreshToken
        {
            Id = 1,
            UserId = 1,
            TokenHash = tokenHash,
            CreatedAtUtc = yesterdayUtc,
            ExpiresAtUtc = expiration,
            RevokedAtUtc = expiration
        };

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshTokenDb);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        refreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(tokenHash);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.LogoutAsync(cookieToken, cancellationToken);

        // Assert
        Assert.IsType<OperationResult<LogoutUserError>.Success>(result);
        refreshTokenHasherMock
            .Verify(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                cookieToken),
            Times.Once);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                tokenHash,
                cancellationToken,
                false),
            Times.Once);
        Assert.Equal(refreshTokenDb.RevokedAtUtc, expiration);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Never);
    }

    [Fact]
    public async Task LogoutAsync_WhenTokenIsNotRevokedAndSaveSucceeds_RevokesTokenAndReturnsOk()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var cookieToken = "plain-refresh-token";
        var tokenHash = "refresh-token-hash";
        var nowUtc = DateTime.UtcNow;
        var yesterdayUtc = nowUtc.AddDays(-1);
        var expiration = yesterdayUtc.AddHours(1);
        var refreshTokenDb = new RefreshToken
        {
            Id = 1,
            UserId = 1,
            TokenHash = tokenHash,
            CreatedAtUtc = yesterdayUtc,
            ExpiresAtUtc = expiration
        };
        var affectedRows = 1;

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshTokenDb);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        refreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(tokenHash);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.LogoutAsync(cookieToken, cancellationToken);

        // Assert
        Assert.IsType<OperationResult<LogoutUserError>.Success>(result);
        refreshTokenHasherMock
            .Verify(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                cookieToken),
            Times.Once);
        refreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                tokenHash,
                cancellationToken,
                false),
            Times.Once);
        Assert.NotNull(refreshTokenDb.RevokedAtUtc);
        Assert.True(refreshTokenDb.RevokedAtUtc >= nowUtc);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task LogoutAsync_WhenTokenIsNotRevokedAndSaveReturnsZero_ReturnsPersistenceError()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var cookieToken = "plain-refresh-token";
        var tokenHash = "refresh-token-hash";
        var nowUtc = DateTime.UtcNow;
        var yesterdayUtc = nowUtc.AddDays(-1);
        var expiration = yesterdayUtc.AddHours(1);
        var refreshTokenDb = new RefreshToken
        {
            Id = 1,
            UserId = 1,
            TokenHash = tokenHash,
            CreatedAtUtc = yesterdayUtc,
            ExpiresAtUtc = expiration
        };
        var affectedRows = 0;

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshTokenDb);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        refreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(tokenHash);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.LogoutAsync(cookieToken, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<LogoutUserError>.Failure>(result);
        Assert.Equal(LogoutUserError.PersistenceError, failure.Error);
        Assert.NotNull(refreshTokenDb.RevokedAtUtc);
        Assert.True(refreshTokenDb.RevokedAtUtc >= nowUtc);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task LogoutAsync_WhenTokenIsNotRevokedAndSaveFails_ReturnsPersistenceError()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;
        var cookieToken = "plain-refresh-token";
        var tokenHash = "refresh-token-hash";
        var nowUtc = DateTime.UtcNow;
        var yesterdayUtc = nowUtc.AddDays(-1);
        var expiration = yesterdayUtc.AddHours(1);
        var refreshTokenDb = new RefreshToken
        {
            Id = 1,
            UserId = 1,
            TokenHash = tokenHash,
            CreatedAtUtc = yesterdayUtc,
            ExpiresAtUtc = expiration
        };
        var persistenceError = PersistenceError.DatabaseError;

        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();

        unitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(refreshTokenRepositoryMock.Object);
        refreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshTokenDb);
        unitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(persistenceError);

        var passwordHasherMock = new Mock<IPasswordHasher<User>>();
        var accessTokenServiceMock = new Mock<IAccessTokenService>();
        var refreshTokenServiceMock = new Mock<IRefreshTokenService>();
        var refreshTokenHasherMock = new Mock<IRefreshTokenHasher>();

        refreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(tokenHash);

        var userService = new UserService(
            unitOfWorkMock.Object,
            passwordHasherMock.Object,
            accessTokenServiceMock.Object,
            refreshTokenServiceMock.Object,
            refreshTokenHasherMock.Object);

        // Act
        var result = await userService.LogoutAsync(cookieToken, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<LogoutUserError>.Failure>(result);
        Assert.Equal(LogoutUserError.PersistenceError, failure.Error);
        Assert.NotNull(refreshTokenDb.RevokedAtUtc);
        Assert.True(refreshTokenDb.RevokedAtUtc >= nowUtc);
        unitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }
}