using Api.Dtos;
using Core.Results;

namespace Api.Services;

public interface IUserService
{
    Task<RegisterResult> RegisterAsync(UserRegisterDto userRegisterDto, CancellationToken cancellationToken);
    Task<LoginResponseDto?> LoginAsync(UserLoginDto userLoginDto, CancellationToken cancellationToken);
    Task<LoginResponseDto?> RefreshTokenAsync(string cookieToken, CancellationToken cancellationToken);
    Task LogoutAsync(string cookieToken, CancellationToken cancellationToken);
}
