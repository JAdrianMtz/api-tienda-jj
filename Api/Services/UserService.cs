using Api.Dtos;
using Core.Authorization;
using Core.Entities;
using Core.Interfaces;
using Core.Results;
using Core.Results.UserErrors;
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

        try
        {
            var affectedRows = await _unitOfWork.SaveAsync(cancellationToken);
            if (affectedRows <= 0)
                return RegisterUserError.PersistenceError;

            return user;
        }
        catch (DbUpdateException ex)
            when (ex.IsUniqueConstraintViolation())
        {
            return RegisterUserError.UsernameAlreadyExists;
        }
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
        await _unitOfWork.SaveAsync(cancellationToken);
        
        return loginResponse;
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
            await _unitOfWork.SaveAsync(cancellationToken);
            return RefreshTokenUserError.ExpiredToken;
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

        return loginResponse;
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
        await _unitOfWork.SaveAsync(cancellationToken);

        return OperationResult<LogoutUserError>.Ok();
    }
}
