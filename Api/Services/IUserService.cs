using Api.Dtos;
using Core.Entities;
using Core.Results;
using Core.Results.UserResults;

namespace Api.Services;

public interface IUserService
{
    Task<ServiceOperationResult<RegisterUserResult, User>> RegisterAsync(
        UserRegisterDto userRegisterDto,
        CancellationToken cancellationToken);
    Task<ServiceOperationResult<LoginUserResult, LoginResponseDto>> LoginAsync(
        UserLoginDto userLoginDto,
        CancellationToken cancellationToken);
    Task<ServiceOperationResult<RefreshTokenUserResult, LoginResponseDto>> RefreshTokenAsync(
        string cookieToken,
        CancellationToken cancellationToken);
    Task<ServiceOperationResult<LogoutUserResult, object>> LogoutAsync(
        string cookieToken,
        CancellationToken cancellationToken);
}
