using Backend.DTOs;

namespace Backend.Services.Auth;

/// <summary>
/// Email and password accounts: sign-up with email confirmation, sign-in, password resets and
/// session management. Failures surface as <see cref="Exceptions.AuthException"/> with a stable
/// error code the frontend can branch on.
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// Creates an unconfirmed account and emails a confirmation link. Always reports that
    /// confirmation is pending, even for an existing address, so the endpoint cannot be used to
    /// find out who has an account.
    /// </summary>
    Task<RegisterResponse> RegisterAsync(RegisterRequest request);

    /// <returns>Whether the account is now confirmed.</returns>
    Task<bool> ConfirmEmailAsync(Guid userId, string token);

    Task<AuthResponse> LoginAsync(LoginRequest request);

    Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request);

    /// <summary>Emails a reset link if the address has an account. Silent either way.</summary>
    Task ForgotPasswordAsync(ForgotPasswordRequest request);

    /// <summary>
    /// Sets a new password from a reset link, confirms the email it was sent to and signs out
    /// every session.
    /// </summary>
    Task ResetPasswordAsync(ResetPasswordRequest request);

    /// <summary>Changes the password and signs out every other session.</summary>
    Task UpdatePasswordAsync(UpdatePasswordRequest request, Guid userId, Guid currentSessionId);

    Task LogoutAsync(Guid userId, Guid sessionId);
    Task LogoutAllAccountsAsync(Guid userId);
}
