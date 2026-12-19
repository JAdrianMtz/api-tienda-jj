using Api.Dtos;
using Core.Authorization;
using Core.Entities;
using Core.Errors;
using Core.Interfaces;
using Core.Results;
using Core.Results.UserErrors;
using Microsoft.AspNetCore.Identity;

namespace Api.Services;

public class UserService : IUserService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IAccessTokenService _accessTokenService;
    private readonly IRefreshTokenService _refreshTokenService;
    private readonly IRefreshTokenHasher _tokenHasher;

    public UserService(
        IUnitOfWork unitOfWork, 
        IPasswordHasher<User> passwordHasher, 
        IAccessTokenService accessTokenService, 
        IRefreshTokenService refreshTokenService, 
        IRefreshTokenHasher tokenHasher)
    {
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _accessTokenService = accessTokenService;
        _refreshTokenService = refreshTokenService;
        _tokenHasher = tokenHasher;
    }

    public async Task<OperationResult<RegisterUserError, User>> RegisterAsync(
        UserRegisterDto userRegisterDto,
        CancellationToken cancellationToken)
    {
        var userExists = await _unitOfWork.Users
            .GetByUsernameAsync(
                userRegisterDto.Username,
                cancellationToken);

        if (userExists is not null)
            return RegisterUserError.UsernameAlreadyExists;

        var defaultRole = (await _unitOfWork.Roles
            .FindAsync(
                r => r.Name == AppRoles.DefaultRole.ToString(),
                cancellationToken))
            .FirstOrDefault();

        if (defaultRole is null)
            return RegisterUserError.DefaultRoleNotFound;

        var user = new User 
        {
            Name = userRegisterDto.Name,
            LastName = userRegisterDto.LastName,
            Username = userRegisterDto.Username,
            Email = userRegisterDto.Email,
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, userRegisterDto.Password);

        var userRole = new UserRoles 
        {
            User = user,
            RoleId = defaultRole.Id,
        };
        user.UserRoles.Add(userRole);
        _unitOfWork.Users.Add(user);

        var saveResult = await _unitOfWork.SaveAsync(cancellationToken);

        return saveResult.Match<OperationResult<RegisterUserError, User>>(
            onSuccess: affectedRows => 
                affectedRows > 0
                    ? user
                    : RegisterUserError.PersistenceError,
            onFailure: error => error switch
            {
                PersistenceError.UniqueConstraintViolation =>
                    RegisterUserError.UsernameAlreadyExists,

                PersistenceError.ConcurrencyConflict =>
                    RegisterUserError.PersistenceError,

                _ => RegisterUserError.PersistenceError
            });
    }

    public async Task<OperationResult<LoginUserError, LoginResponseDto>> LoginAsync(
        UserLoginDto userLoginDto,
        CancellationToken cancellationToken)
    {
        var user = await _unitOfWork.Users
            .GetByUsernameAsync(
                userLoginDto.Username, 
                cancellationToken, 
                noTracking: false);
        if (user is null)
            return LoginUserError.InvalidCredentials;

        var verifyPassword = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, userLoginDto.Password);
        if (verifyPassword == PasswordVerificationResult.Failed)
            return LoginUserError.InvalidCredentials;

        if (verifyPassword == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = _passwordHasher.HashPassword(user, userLoginDto.Password);

        var (accessToken, expiresAtUtc) = _accessTokenService.Build(user);
        var (refreshToken, plainRefreshToken) = _refreshTokenService.Create(user.Id);
        var loginResponse = new LoginResponseDto
        {
            AccessToken = accessToken,
            ExpiresAtUtc = expiresAtUtc,
            RefreshToken = plainRefreshToken,
            RefreshTokenExpiresAtUtc = refreshToken.ExpiresAtUtc
        };

        _unitOfWork.RefreshTokens.Add(refreshToken);
        var saveResult = await _unitOfWork.SaveAsync(cancellationToken);

        return saveResult.Match<OperationResult<LoginUserError, LoginResponseDto>>(
            onSuccess: affectedRows =>
                affectedRows > 0
                    ? loginResponse
                    : LoginUserError.PersistenceError,
            onFailure: _ => LoginUserError.PersistenceError);
    }

    public async Task<OperationResult<RefreshTokenUserError, LoginResponseDto>> RefreshTokenAsync(
        string cookieToken,
        CancellationToken cancellationToken)
    {
        var tokenHash = _tokenHasher.ComputeHash(cookieToken);
        var refreshTokenDb = await _unitOfWork.RefreshTokens.GetByTokenHashAsync(
            tokenHash,
            cancellationToken,
            noTracking: false);
        if (refreshTokenDb is null || refreshTokenDb.RevokedAtUtc is not null)
            return RefreshTokenUserError.InvalidToken;

        refreshTokenDb.RevokedAtUtc = DateTime.UtcNow;
        if (refreshTokenDb.IsExpired)
        {
            var revokedResult = await _unitOfWork.SaveAsync(cancellationToken);

            return revokedResult.Match<OperationResult<RefreshTokenUserError, LoginResponseDto>>(
                onSuccess: affectedRows =>
                    affectedRows > 0
                        ? RefreshTokenUserError.ExpiredToken
                        : RefreshTokenUserError.PersistenceError,
                onFailure: _ => RefreshTokenUserError.PersistenceError);
        }

        var (accessToken, expiresAtUtc) = _accessTokenService.Build(refreshTokenDb.User);
        var (newRefreshToken, plainRefreshToken) = _refreshTokenService.Create(refreshTokenDb.User.Id);
        var loginResponse = new LoginResponseDto
        {
            AccessToken = accessToken,
            ExpiresAtUtc = expiresAtUtc,
            RefreshToken = plainRefreshToken,
            RefreshTokenExpiresAtUtc = newRefreshToken.ExpiresAtUtc
        };

        _unitOfWork.RefreshTokens.Add(newRefreshToken);
        var saveResult = await _unitOfWork.SaveAsync(cancellationToken);

        return saveResult.Match<OperationResult<RefreshTokenUserError, LoginResponseDto>>(
            onSuccess: affectedRows =>
                affectedRows > 0
                    ? loginResponse
                    : RefreshTokenUserError.PersistenceError,
            onFailure: _ => RefreshTokenUserError.PersistenceError);
    }

    public async Task<OperationResult<LogoutUserError>> LogoutAsync(
        string refreshToken,
        CancellationToken cancellationToken)
    {
        var tokenHash = _tokenHasher.ComputeHash(refreshToken);
        var refreshTokenDb = await _unitOfWork.RefreshTokens.GetByTokenHashAsync(
            tokenHash,
            cancellationToken,
            noTracking: false);
        if (refreshTokenDb is null || refreshTokenDb.RevokedAtUtc is not null)
            return OperationResult<LogoutUserError>.Ok();

        refreshTokenDb.RevokedAtUtc = DateTime.UtcNow;
        var saveResult = await _unitOfWork.SaveAsync(cancellationToken);

        return saveResult.Match<OperationResult<LogoutUserError>>(
            onSuccess: affectedRows =>
                affectedRows > 0
                    ? OperationResult<LogoutUserError>.Ok()
                    : LogoutUserError.PersistenceError,
            onFailure: _ => LogoutUserError.PersistenceError);
    }
}
