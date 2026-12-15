using Api.Dtos;
using Core.Entities;
using Core.Results;
using Core.Results.UserErrors;

namespace Api.Services;

public interface IUserService
{
    Task<OperationResult<RegisterUserError, User>> RegisterAsync(
        UserRegisterDto userRegisterDto,
        CancellationToken cancellationToken);
    Task<OperationResult<LoginUserError, LoginResponseDto>> LoginAsync(
        UserLoginDto userLoginDto,
        CancellationToken cancellationToken);
    Task<OperationResult<RefreshTokenUserError, LoginResponseDto>> RefreshTokenAsync(
        string cookieToken,
        CancellationToken cancellationToken);
    Task<OperationResult<LogoutUserError>> LogoutAsync(
        string cookieToken,
        CancellationToken cancellationToken);
}
