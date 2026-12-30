using Api.Dtos;
using ApiTienda.UnitTests.Services.UserServiceTests.Helpers;
using Core.Entities;
using Core.Errors;
using Core.Results;
using Core.Results.UserErrors;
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

        var context = new UserServiceTestContext();

        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync((RefreshToken?)null);

        context.RefreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(tokenHash);

        // Act
        var result = await context.UserService
            .RefreshTokenAsync(cookieToken, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RefreshTokenUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(RefreshTokenUserError.InvalidToken, failure.Error);
        context.RefreshTokenHasherMock
            .Verify(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                cookieToken),
            Times.Once);
        context.RefreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                tokenHash,
                cancellationToken,
                false),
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

        var context = new UserServiceTestContext();

        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshToken);

        context.RefreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(tokenHash);

        // Act
        var result = await context.UserService
            .RefreshTokenAsync(cookieToken, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RefreshTokenUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(RefreshTokenUserError.InvalidToken, failure.Error);
        Assert.Equal(nowUtc, refreshToken.RevokedAtUtc);
        context.RefreshTokenHasherMock
            .Verify(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                cookieToken),
            Times.Once);
        context.RefreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                tokenHash,
                cancellationToken,
                false),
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

        var context = new UserServiceTestContext();

        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshToken);

        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        context.RefreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(tokenHash);

        // Act
        var result = await context.UserService
            .RefreshTokenAsync(cookieToken, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RefreshTokenUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(RefreshTokenUserError.ExpiredToken, failure.Error);
        Assert.NotNull(refreshToken.RevokedAtUtc);
        Assert.True(refreshToken.RevokedAtUtc >= yesterdayUtc);
        context.RefreshTokenHasherMock
            .Verify(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                cookieToken),
            Times.Once);
        context.RefreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                tokenHash,
                cancellationToken,
                false),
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

        var context = new UserServiceTestContext();

        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshToken);

        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        context.RefreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(tokenHash);

        // Act
        var result = await context.UserService
            .RefreshTokenAsync(cookieToken, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RefreshTokenUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(RefreshTokenUserError.PersistenceError, failure.Error);
        Assert.NotNull(refreshToken.RevokedAtUtc);
        Assert.True(refreshToken.RevokedAtUtc >= yesterdayUtc);
        context.RefreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Never);
        context.UnitOfWorkMock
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

        var context = new UserServiceTestContext();

        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshToken);

        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(persistenceError);

        context.RefreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(tokenHash);

        // Act
        var result = await context.UserService
            .RefreshTokenAsync(cookieToken, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RefreshTokenUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(RefreshTokenUserError.PersistenceError, failure.Error);
        Assert.NotNull(refreshToken.RevokedAtUtc);
        Assert.True(refreshToken.RevokedAtUtc >= yesterdayUtc);
        context.RefreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Never);
        context.UnitOfWorkMock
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

        var context = new UserServiceTestContext();

        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshTokenDb);
        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);

        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        context.AccessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));

        context.RefreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((newRefreshToken, plainRefreshToken));

        context.RefreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(prevTokenHash);

        // Act
        var result = await context.UserService
            .RefreshTokenAsync(cookieToken, cancellationToken);

        // Assert
        var success = Assert.IsType<OperationResult<RefreshTokenUserError, LoginResponseDto>.Success>(result);
        Assert.NotNull(success.Value);
        Assert.NotNull(refreshTokenDb.RevokedAtUtc);
        Assert.True(refreshTokenDb.RevokedAtUtc >= nowUtc);
        Assert.Equivalent(loginResponseDto, success.Value);
        context.RefreshTokenHasherMock
            .Verify(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                cookieToken),
            Times.Once);
        context.RefreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                prevTokenHash,
                cancellationToken,
                false),
            Times.Once);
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
        Assert.Same(newRefreshToken, capturedRefreshToken);
        context.UnitOfWorkMock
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

        var context = new UserServiceTestContext();

        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshTokenDb);
        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);

        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(affectedRows);

        context.AccessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));

        context.RefreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((newRefreshToken, plainRefreshToken));

        context.RefreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(prevTokenHash);

        // Act
        var result = await context.UserService
            .RefreshTokenAsync(cookieToken, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RefreshTokenUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(RefreshTokenUserError.PersistenceError, failure.Error);
        Assert.NotNull(refreshTokenDb.RevokedAtUtc);
        Assert.True(refreshTokenDb.RevokedAtUtc >= nowUtc);
        context.RefreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.Same(newRefreshToken, capturedRefreshToken);
        context.UnitOfWorkMock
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

        var context = new UserServiceTestContext();

        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.GetByTokenHashAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<bool>()))
            .ReturnsAsync(refreshTokenDb);
        context.RefreshTokenRepositoryMock
            .Setup(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()))
            .Callback<RefreshToken>(rt => capturedRefreshToken = rt);

        context.UnitOfWorkMock
            .Setup(uow => uow.SaveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(persistenceError);

        context.AccessTokenServiceMock
            .Setup(accessTokenService => accessTokenService.Build(
                It.IsAny<User>()))
            .Returns((accessToken, expiration));

        context.RefreshTokenServiceMock
            .Setup(refreshTokenService => refreshTokenService.Create(
                It.IsAny<int>()))
            .Returns((newRefreshToken, plainRefreshToken));

        context.RefreshTokenHasherMock
            .Setup(refreshTokenHasher => refreshTokenHasher.ComputeHash(
                It.IsAny<string>()))
            .Returns(prevTokenHash);

        // Act
        var result = await context.UserService
            .RefreshTokenAsync(cookieToken, cancellationToken);

        // Assert
        var failure = Assert.IsType<OperationResult<RefreshTokenUserError, LoginResponseDto>.Failure>(result);
        Assert.Equal(RefreshTokenUserError.PersistenceError, failure.Error);
        Assert.NotNull(refreshTokenDb.RevokedAtUtc);
        Assert.True(refreshTokenDb.RevokedAtUtc >= nowUtc);
        context.RefreshTokenRepositoryMock
            .Verify(refreshTokenRepository => refreshTokenRepository.Add(
                It.IsAny<RefreshToken>()),
            Times.Once);
        Assert.Same(newRefreshToken, capturedRefreshToken);
        context.UnitOfWorkMock
            .Verify(uow => uow.SaveAsync(
                cancellationToken),
            Times.Once);
    }
}
