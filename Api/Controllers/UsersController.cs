using Api.Dtos;
using Api.Services;
using Core.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

public class UsersController : BaseApiController
{
    private readonly IUserService _userService;
    private readonly IWebHostEnvironment _environment;

    public UsersController(IUserService userService, IWebHostEnvironment environment)
    {
        _userService = userService;
        _environment = environment;
    }

    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> RegisterAsync(UserRegisterDto userRegisterDto, CancellationToken cancellationToken)
    {
        var result = await _userService.RegisterAsync(userRegisterDto, cancellationToken);
        if (result.Succeeded)
        {
            return StatusCode(
                StatusCodes.Status201Created,
                new { message = "Usuario registrado correctamente" });
        }

        return result.Error switch
        {
                RegisterError.UsernameAlreadyExists =>
                    Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "Conflicto al registrar usuario",
                        detail: "El nombre de usuario no está disponible."),

                RegisterError.DefaultRoleNotFound or RegisterError.PersistenceError =>
                    Problem(
                        statusCode: StatusCodes.Status500InternalServerError,
                        title: "Error interno del servidor",
                        detail: "No fue posible completar el registro."),

                _ => Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Error interno del servidor",
                    detail: "No fue posible completar el registro.")
        };
    }

    [HttpPost("login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponseDto>> LoginAsync(UserLoginDto userLoginDto, CancellationToken cancellationToken) 
    { 
        var loginResult = await _userService.LoginAsync(userLoginDto, cancellationToken);
        if (loginResult is null)
        {
            return Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Credenciales incorretas",
                detail: "El nombre de usuario o la contraseña son incorrectos.");
        }

        SetRefreshTokenInCookie(loginResult.RefreshToken, loginResult.RefreshTokenExpiresAtUtc);
        return loginResult;
    }

    [HttpPost("refresh-token")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponseDto>> RefreshTokenAsync(CancellationToken cancellationToken)
    {
        if(!Request.Cookies.TryGetValue("refreshToken", out var cookieToken))
        {
            return Unauthorized();
        }

        var refreshTokenResponse = await _userService.RefreshTokenAsync(cookieToken, cancellationToken);
        if (refreshTokenResponse is null)
        {
            return Unauthorized();
        }

        SetRefreshTokenInCookie(refreshTokenResponse.RefreshToken, refreshTokenResponse.RefreshTokenExpiresAtUtc);
        return refreshTokenResponse;
    }

    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult> LogoutAsync(CancellationToken cancellationToken)
    {
        if (Request.Cookies.TryGetValue("refreshToken", out var cookieToken))
        {
            await _userService.LogoutAsync(cookieToken, cancellationToken);
        }

        Response.Cookies.Delete("refreshToken", new CookieOptions
        {
            Path = "/"
        });
        
        return NoContent();
    }

    private void SetRefreshTokenInCookie(string refreshToken, DateTime expirationDate) 
    {
        var cookieOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = !_environment.IsDevelopment(),
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = expirationDate
        };

        Response.Cookies.Append("refreshToken", refreshToken, cookieOptions);
    }
}
