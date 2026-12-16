using Backend.DTOs;
using Backend.Infrastructure;
using Backend.Services.Auth;
using Backend.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Backend.Controllers;

[ApiController]
[Route("[controller]")]
public class AuthController(IAuthService authService, IOptions<AppSettings> appSettings)
    : BaseController
{
    /// <summary>
    /// HttpOnly cookie holding the refresh token. Scoped to <c>/auth</c> so it is only sent to
    /// refresh and logout; SameSite=Strict works because the site and API share a registrable domain.
    /// </summary>
    public const string RefreshCookieName = "mt_refresh";
    private const string RefreshCookiePath = "/auth";

    private readonly IAuthService _authService = authService;
    private readonly AppSettings _appSettings = appSettings.Value;

    [HttpPost("register")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<RegisterResponse>> RegisterAsync(
        [FromBody] RegisterRequest request
    )
    {
        var response = await _authService.RegisterAsync(request);

        if (response.RequiresEmailConfirmation)
            return Accepted(new { message = response.Message });

        return StatusCode(201, response);
    }

    [HttpGet("confirm-email")]
    [EnableRateLimiting("token")]
    public async Task<IActionResult> ConfirmEmailAsync(
        [FromQuery] Guid userId,
        [FromQuery] string token
    )
    {
        var fragment = await _authService.ConfirmEmailAsync(userId, token)
            ? $"success_message={Uri.EscapeDataString("Email confirmed! You can now log in.")}"
            : $"error_description={Uri.EscapeDataString("This confirmation link is invalid or has expired. Register again to get a new one.")}";

        return Redirect($"{_appSettings.FrontendUrl}/login#{fragment}");
    }

    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> LoginAsync([FromBody] LoginRequest request)
    {
        return Ok(StartSession(await _authService.LoginAsync(request)));
    }

    [HttpPost("refresh")]
    [EnableRateLimiting("refresh")]
    public async Task<ActionResult<AuthResponse>> RefreshTokenAsync()
    {
        var refreshToken = Request.Cookies[RefreshCookieName];
        if (string.IsNullOrEmpty(refreshToken))
            throw AuthErrors.SessionExpired("refresh_token_missing");

        return Ok(StartSession(await _authService.RefreshTokenAsync(refreshToken)));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> LogoutAsync()
    {
        await _authService.LogoutAsync(GetUserId(), ClaimsHelper.GetSessionId(User));
        Response.Cookies.Delete(RefreshCookieName, RefreshCookieOptions());
        return NoContent();
    }

    [HttpPost("logout-all")]
    [Authorize]
    public async Task<IActionResult> LogoutAllAsync()
    {
        await _authService.LogoutAllAccountsAsync(GetUserId());
        Response.Cookies.Delete(RefreshCookieName, RefreshCookieOptions());
        return NoContent();
    }

    [HttpPost("forgot-password")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ForgotPasswordAsync([FromBody] ForgotPasswordRequest request)
    {
        await _authService.ForgotPasswordAsync(request);
        return Ok();
    }

    [HttpPost("reset-password")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ResetPasswordAsync([FromBody] ResetPasswordRequest request)
    {
        await _authService.ResetPasswordAsync(request);
        return NoContent();
    }

    [HttpPost("update-password")]
    [Authorize]
    public async Task<IActionResult> UpdatePasswordAsync([FromBody] UpdatePasswordRequest request)
    {
        await _authService.UpdatePasswordAsync(
            request,
            GetUserId(),
            ClaimsHelper.GetSessionId(User)
        );
        return NoContent();
    }

    private AuthResponse StartSession(SessionTokens tokens)
    {
        Response.Cookies.Append(
            RefreshCookieName,
            tokens.RefreshToken,
            RefreshCookieOptions(tokens.RefreshTokenExpiresAt)
        );
        return new AuthResponse { AccessToken = tokens.AccessToken, ExpiresIn = tokens.ExpiresIn };
    }

    private static CookieOptions RefreshCookieOptions(DateTimeOffset? expires = null) =>
        new()
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = RefreshCookiePath,
            Expires = expires,
            IsEssential = true,
        };
}
