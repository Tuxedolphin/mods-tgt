using Backend.Exceptions;
using Microsoft.AspNetCore.Identity;

namespace Backend.Services.Auth;

public static class AuthErrors
{
    public static AuthException InvalidCredentials() =>
        new(401, "Invalid email or password.", "invalid_credentials");

    public static AuthException EmailNotConfirmed() =>
        new(403, "Please confirm your email address first.", "email_not_confirmed");

    public static AuthException SessionExpired(string errorCode = "session_expired") =>
        new(401, "Session expired. Please log in again.", errorCode);

    public static AuthException LinkExpired() =>
        new(401, "This link has expired. Please request a new one.", "otp_expired");

    public static AuthException SamePassword() =>
        new(400, "New password must be different from the current password.", "same_password");

    public static AuthException WrongCurrentPassword() =>
        new(400, "Current password is incorrect.", "current_password_mismatch");

    public static AuthException NotAuthenticated() =>
        new(401, "User ID not found in token.", "bad_jwt");

    public static AuthException FromIdentity(IdentityResult result)
    {
        var error = result.Errors.FirstOrDefault();

        return error?.Code switch
        {
            null => new(400, "Invalid request.", "validation_failed"),
            "InvalidEmail" or "InvalidUserName" => new(
                400,
                "Invalid email address.",
                "validation_failed"
            ),
            "PasswordMismatch" => WrongCurrentPassword(),
            "InvalidToken" => LinkExpired(),
            _ when error.Code.StartsWith("Password") => new(
                400,
                error.Description,
                "weak_password"
            ),
            _ => new(400, error.Description, "validation_failed"),
        };
    }
}
