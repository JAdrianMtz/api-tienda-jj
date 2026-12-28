using Api.Dtos;
using Api.Services;
using Core.Entities;
using Core.Errors;
using Core.Interfaces;
using Core.Results;
using Core.Results.UserErrors;
using Microsoft.AspNetCore.Identity;
using Moq;

namespace ApiTienda.UnitTests.Services.UserServiceTests;

public class RefreshTokenUserTests
{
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
}
