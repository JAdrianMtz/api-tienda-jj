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
}
