using Api.Dtos;
using Core.Authorization;
using Core.Entities;
using Core.Interfaces;
using Core.Results;
using Core.Results.UserResults;
using Infrastructure.Extensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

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

    public async Task<ServiceOperationResult<RegisterUserResult, User>> RegisterAsync(
        UserRegisterDto userRegisterDto,
        CancellationToken cancellationToken)
    {
        var userExists = await _unitOfWork.Users
            .GetByUsernameAsync(
                userRegisterDto.Username,
                cancellationToken);

        if (userExists is not null)
        {
            return new (
                RegisterUserResult.UsernameAlreadyExists,
                null);
        }

        var defaultRole = (await _unitOfWork.Roles
            .FindAsync(
                r => r.Name == AppRoles.DefaultRole.ToString(),
                cancellationToken))
            .FirstOrDefault();

        if (defaultRole is null)
        {
            return new (
                RegisterUserResult.DefaultRoleNotFound,
                null);
        }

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

        try
        {
            var affectedRows = await _unitOfWork.SaveAsync(cancellationToken);
            if (affectedRows <= 0)
            {
                return new (
                    RegisterUserResult.PersistenceError,
                    null);
            }

            return new (
                RegisterUserResult.Success,
                user);
        }
        catch (DbUpdateException ex)
            when (ex.IsUniqueConstraintViolation())
        {
            return new (
                RegisterUserResult.UsernameAlreadyExists,
                null);
        }
    }

    public async Task<ServiceOperationResult<LoginUserResult, LoginResponseDto>> LoginAsync(
        UserLoginDto userLoginDto,
        CancellationToken cancellationToken)
    {
        var user = await _unitOfWork.Users
            .GetByUsernameAsync(
                userLoginDto.Username, 
                cancellationToken, 
                noTracking: false);
        if (user is null)
            return new (
                LoginUserResult.InvalidCredentials,
                null);

        var verifyPassword = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, userLoginDto.Password);
        if (verifyPassword == PasswordVerificationResult.Failed)
            return new(
                LoginUserResult.InvalidCredentials,
                null);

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
        await _unitOfWork.SaveAsync(cancellationToken);
        
        return new(
            LoginUserResult.Success,
            loginResponse);
    }

    public async Task<ServiceOperationResult<RefreshTokenUserResult, LoginResponseDto>> RefreshTokenAsync(
        string cookieToken,
        CancellationToken cancellationToken)
    {
        var tokenHash = _tokenHasher.ComputeHash(cookieToken);
        var refreshTokenDb = await _unitOfWork.RefreshTokens.GetByTokenHashAsync(
            tokenHash,
            cancellationToken,
            noTracking: false);
        if (refreshTokenDb is null || refreshTokenDb.RevokedAtUtc is not null)
            return new (
                RefreshTokenUserResult.InvalidToken,
                null);

        refreshTokenDb.RevokedAtUtc = DateTime.UtcNow;
        if (refreshTokenDb.IsExpired)
        {
            await _unitOfWork.SaveAsync(cancellationToken);
            return new(
                RefreshTokenUserResult.ExpiredToken,
                null);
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
        await _unitOfWork.SaveAsync(cancellationToken);

        return new(
            RefreshTokenUserResult.Success,
            loginResponse);
    }

    public async Task<ServiceOperationResult<LogoutUserResult, object>> LogoutAsync(
        string refreshToken,
        CancellationToken cancellationToken)
    {
        var tokenHash = _tokenHasher.ComputeHash(refreshToken);
        var refreshTokenDb = await _unitOfWork.RefreshTokens.GetByTokenHashAsync(
            tokenHash,
            cancellationToken,
            noTracking: false);
        if (refreshTokenDb is null || refreshTokenDb.RevokedAtUtc is not null)
            return new(LogoutUserResult.Success, null);

        refreshTokenDb.RevokedAtUtc = DateTime.UtcNow;
        await _unitOfWork.SaveAsync(cancellationToken);

        return new(LogoutUserResult.Success, null);
    }
}
