using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs;

public record LoginRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    [MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
    public string Password { get; init; } = string.Empty;
}

public record RegisterRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    public string Password { get; init; } = string.Empty;
}

/// <summary>A new or refreshed session as the services issue it.</summary>
public record SessionTokens
{
    public required string AccessToken { get; init; }
    public required long ExpiresIn { get; init; }
    public required string RefreshToken { get; init; }
    public required DateTimeOffset RefreshTokenExpiresAt { get; init; }
}

/// <summary>
/// What clients receive after login or refresh. The refresh token travels only in an HttpOnly
/// cookie so page scripts can never read it.
/// </summary>
public record AuthResponse
{
    public required string AccessToken { get; init; }
    public required long ExpiresIn { get; init; }
    public string TokenType { get; init; } = "bearer";
}

public record RegisterResponse
{
    public required bool RequiresEmailConfirmation { get; init; }
    public string Message { get; init; } = string.Empty;
}

public record MeResponse
{
    public string? Username { get; init; }
}

public record ForgotPasswordRequest
{
    [Required]
    [EmailAddress]
    public required string Email { get; init; }
}

public record ResetPasswordRequest
{
    [Required]
    public required string TokenHash { get; init; }

    [Required]
    [MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
    public required string Password { get; init; }
}

public record UpdatePasswordRequest
{
    [Required]
    public required string OldPassword { get; init; }

    [Required]
    [MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
    public required string NewPassword { get; init; }
}
