using Api.Services;
using Core.Entities;
using Core.Errors;
using Core.Interfaces;
using Core.Results;
using Core.Results.UserErrors;
using Microsoft.AspNetCore.Identity;
using Moq;

namespace ApiTienda.UnitTests.Services.UserServiceTests;

public class LogoutUserTests
{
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
