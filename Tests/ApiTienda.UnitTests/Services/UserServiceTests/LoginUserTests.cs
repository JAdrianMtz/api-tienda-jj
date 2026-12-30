using Api.Dtos;
using Api.Services;
using ApiTienda.UnitTests.Services.UserServiceTests.Helpers;
using Core.Entities;
using Core.Errors;
using Core.Interfaces;
using Core.Results;
using Core.Results.UserErrors;
using Microsoft.AspNetCore.Identity;
using Moq;

namespace ApiTienda.UnitTests.Services.UserServiceTests;

public class LoginUserTests
{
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

        var context = new UserServiceTestContext();

        context.UserRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((User?)null);

        // Act
        var result = await context.UserService
            .LoginAsync(userLoginDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<LoginUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(LoginUserError.InvalidCredentials, failure.Error);
        context.UserRepositoryMock
            .Verify(userRepository => userRepository.GetByUsernameAsync(
                userLoginDto.Username,
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        context.PasswordHasherMock
            .Verify(passwordHasher => passwordHasher.VerifyHashedPassword(
                It.IsAny<User>(),
                It.IsAny<string>(),
                It.IsAny<string>()),
            Times.Never);
        context.AccessTokenServiceMock
            .Verify(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()),
            Times.Never);
        context.RefreshTokenServiceMock
            .Verify(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()),
            Times.Never);
        context.RefreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Never);
        context.UnitOfWorkMock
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

        var context = new UserServiceTestContext();

        context.UserRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(user);

        context.PasswordHasherMock
            .Setup(passwordHasher => passwordHasher.VerifyHashedPassword(
                It.IsAny<User>(),
                It.IsAny<string>(),
                It.IsAny<string>()))
            .Returns(PasswordVerificationResult.Failed);

        // Act
        var result = await context.UserService
            .LoginAsync(userLoginDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<LoginUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(LoginUserError.InvalidCredentials, failure.Error);
        context.UserRepositoryMock
            .Verify(userRepository => userRepository.GetByUsernameAsync(
                userLoginDto.Username,
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        context.PasswordHasherMock
            .Verify(passwordHasher => passwordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                userLoginDto.Password),
            Times.Once);
        context.AccessTokenServiceMock
            .Verify(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()),
            Times.Never);
        context.RefreshTokenServiceMock
            .Verify(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()),
            Times.Never);
        context.RefreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Never);
        context.UnitOfWorkMock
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

        var context = new UserServiceTestContext();

        context.UserRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(user);

        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);

        context.PasswordHasherMock
            .Setup(passwordHasher => passwordHasher.VerifyHashedPassword(
                It.IsAny<User>(),
                It.IsAny<string>(),
                It.IsAny<string>()))
            .Returns(PasswordVerificationResult.SuccessRehashNeeded);
        context.PasswordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(),
                It.IsAny<string>()))
            .Returns(newPasswordHash);

        context.AccessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));

        context.RefreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((refreshToken, plainRefreshToken));

        // Act
        var result = await context.UserService
            .LoginAsync(userLoginDto, cancellationToken);

        // Assert
        var success = Assert.IsType<OperationResult<LoginUserError, LoginResponseDto>.Success>(result);
        Assert.NotNull(success.Value);
        Assert.Equivalent(loginResponseDto, success.Value);
        context.UserRepositoryMock
            .Verify(userRepository => userRepository.GetByUsernameAsync(
                userLoginDto.Username,
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        context.PasswordHasherMock
            .Verify(passwordHasher => passwordHasher.VerifyHashedPassword(
                user,
                oldPasswordHash,
                userLoginDto.Password),
            Times.Once);
        context.PasswordHasherMock
            .Verify(passwordHasher => passwordHasher.HashPassword(
                user,
                userLoginDto.Password),
            Times.Once);
        Assert.Equal(newPasswordHash, user.PasswordHash);
        context.AccessTokenServiceMock
            .Verify(accessTokenService => accessTokenService.Build(
                user),
            Times.Once);
        context.RefreshTokenServiceMock
            .Verify(refreshTokenService => refreshTokenService.Create(
                user.Id),
            Times.Once);
        context.RefreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.Same(refreshToken, capturedRefreshToken);
        context.UnitOfWorkMock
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

        var context = new UserServiceTestContext();

        context.UserRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(user);

        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);

        context.PasswordHasherMock
            .Setup(passwordHasher => passwordHasher.VerifyHashedPassword(
                It.IsAny<User>(),
                It.IsAny<string>(),
                It.IsAny<string>()))
            .Returns(PasswordVerificationResult.SuccessRehashNeeded);
        context.PasswordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(),
                It.IsAny<string>()))
            .Returns(newPasswordHash);

        context.AccessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));

        context.RefreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((refreshToken, plainRefreshToken));

        // Act
        var result = await context.UserService
            .LoginAsync(userLoginDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<LoginUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(LoginUserError.PersistenceError, failure.Error);
        context.RefreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.Same(refreshToken, capturedRefreshToken);
        context.UnitOfWorkMock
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

        var context = new UserServiceTestContext();

        context.UserRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(user);

        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(persistenceError);

        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);

        context.PasswordHasherMock
            .Setup(passwordHasher => passwordHasher.VerifyHashedPassword(
                It.IsAny<User>(),
                It.IsAny<string>(),
                It.IsAny<string>()))
            .Returns(PasswordVerificationResult.SuccessRehashNeeded);
        context.PasswordHasherMock
            .Setup(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(),
                It.IsAny<string>()))
            .Returns(newPasswordHash);

        context.AccessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));

        context.RefreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((refreshToken, plainRefreshToken));

        // Act
        var result = await context.UserService
            .LoginAsync(userLoginDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<LoginUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(LoginUserError.PersistenceError, failure.Error);
        context.RefreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.Same(refreshToken, capturedRefreshToken);
        context.UnitOfWorkMock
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

        var context = new UserServiceTestContext();

        context.UserRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(user);

        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);

        context.PasswordHasherMock
            .Setup(passwordHasher => passwordHasher.VerifyHashedPassword(
                It.IsAny<User>(),
                It.IsAny<string>(),
                It.IsAny<string>()))
            .Returns(PasswordVerificationResult.Success);

        context.AccessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));

        context.RefreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((refreshToken, plainRefreshToken));

        // Act
        var result = await context.UserService
            .LoginAsync(userLoginDto, cancellationToken);

        // Assert
        var success = Assert.IsType<OperationResult<LoginUserError, LoginResponseDto>.Success>(result);
        Assert.NotNull(success.Value);
        Assert.Equivalent(loginResponseDto, success.Value);
        context.UserRepositoryMock
            .Verify(userRepository => userRepository.GetByUsernameAsync(
                userLoginDto.Username,
                cancellationToken,
                It.IsAny<bool>()),
            Times.Once);
        context.PasswordHasherMock
            .Verify(passwordHasher => passwordHasher.VerifyHashedPassword(
                user,
                passwordHash,
                userLoginDto.Password),
            Times.Once);
        context.PasswordHasherMock
            .Verify(passwordHasher => passwordHasher.HashPassword(
                It.IsAny<User>(),
                It.IsAny<string>()),
            Times.Never);
        Assert.Equal(passwordHash, user.PasswordHash);
        context.AccessTokenServiceMock
            .Verify(accessTokenService => accessTokenService.Build(
                user),
            Times.Once);
        context.RefreshTokenServiceMock
            .Verify(refreshTokenService => refreshTokenService.Create(
                user.Id),
            Times.Once);
        context.RefreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.Same(refreshToken, capturedRefreshToken);
        context.UnitOfWorkMock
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

        var context = new UserServiceTestContext();

        context.UserRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(user);

        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);

        context.PasswordHasherMock
            .Setup(passwordHasher => passwordHasher.VerifyHashedPassword(
                It.IsAny<User>(),
                It.IsAny<string>(),
                It.IsAny<string>()))
            .Returns(PasswordVerificationResult.Success);

        context.AccessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));

        context.RefreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((refreshToken, plainRefreshToken));

        // Act
        var result = await context.UserService
            .LoginAsync(userLoginDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<LoginUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(LoginUserError.PersistenceError, failure.Error);
        context.RefreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.Same(refreshToken, capturedRefreshToken);
        context.UnitOfWorkMock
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

        var context = new UserServiceTestContext();

        context.UserRepositoryMock
            .Setup(userRepository => userRepository.GetByUsernameAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(user);

        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(persistenceError);

        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);

        context.PasswordHasherMock
            .Setup(passwordHasher => passwordHasher.VerifyHashedPassword(
                It.IsAny<User>(),
                It.IsAny<string>(),
                It.IsAny<string>()))
            .Returns(PasswordVerificationResult.Success);

        context.AccessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));

        context.RefreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((refreshToken, plainRefreshToken));

        // Act
        var result = await context.UserService
            .LoginAsync(userLoginDto, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<LoginUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(LoginUserError.PersistenceError, failure.Error);
        context.RefreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.Same(refreshToken, capturedRefreshToken);
        context.UnitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }
}
