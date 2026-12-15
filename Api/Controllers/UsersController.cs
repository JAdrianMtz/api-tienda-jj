using Api.Dtos;
using Api.Services;
using Core.Results.UserErrors;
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
        var registerResult = await _userService.RegisterAsync(userRegisterDto, cancellationToken);

        return registerResult.Match<ActionResult>(
            onSuccess: _ => 
                StatusCode(
                    StatusCodes.Status201Created,
                    new { message = "Usuario registrado correctamente" }),
            onFailure: error => error switch
            {
                RegisterUserError.UsernameAlreadyExists =>
                    Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "Conflicto al registrar usuario",
                        detail: "El nombre de usuario no está disponible."),

                RegisterUserError.DefaultRoleNotFound or RegisterUserError.PersistenceError =>
                    Problem(
                        statusCode: StatusCodes.Status500InternalServerError,
                        title: "Error interno del servidor",
                        detail: "No fue posible completar el registro."),

                _ => Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Error interno del servidor",
                    detail: "No fue posible completar el registro.")
            }
        );
    }

    [HttpPost("login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponseDto>> LoginAsync(UserLoginDto userLoginDto, CancellationToken cancellationToken) 
    { 
        var loginResult = await _userService.LoginAsync(userLoginDto, cancellationToken);
        
        return loginResult.Match<ActionResult<LoginResponseDto>>(
            onSuccess: loginResponse => {
                SetRefreshTokenInCookie(loginResponse.RefreshToken, loginResponse.RefreshTokenExpiresAtUtc);
                return Ok(loginResponse);
            },
            onFailure: _ => 
                Problem(
                    statusCode: StatusCodes.Status401Unauthorized,
                    title: "Credenciales incorrectas",
                    detail: "El nombre de usuario o la contraseña son incorrectos.")
        );
    }

    [HttpPost("refresh-token")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponseDto>> RefreshTokenAsync(CancellationToken cancellationToken)
    {
        if(!Request.Cookies.TryGetValue("refreshToken", out var cookieToken))
        {
            return Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Refresh token requerido",
                detail: "No se encontró el refresh token en las cookies de la solicitud.");
        }

        var refreshTokenResult = await _userService.RefreshTokenAsync(cookieToken, cancellationToken);
        
        return refreshTokenResult.Match<ActionResult<LoginResponseDto>>(
            onSuccess: loginResponse => {
                SetRefreshTokenInCookie(loginResponse.RefreshToken, loginResponse.RefreshTokenExpiresAtUtc);
                return Ok(loginResponse);
            },
            onFailure: _ => Unauthorized()
        );
    }

    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> LogoutAsync(CancellationToken cancellationToken)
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
