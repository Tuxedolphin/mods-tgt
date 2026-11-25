using Backend.DTOs;

namespace Backend.Services.Auth;

public interface IAuthService
{
    Task<RegisterResponse> RegisterAsync(RegisterRequest request);
    Task<bool> ConfirmEmailAsync(Guid userId, string token);
    Task<AuthResponse> LoginAsync(LoginRequest request);

    Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request);

    Task ForgotPasswordAsync(ForgotPasswordRequest request);

    Task ResetPasswordAsync(ResetPasswordRequest request);

    Task UpdatePasswordAsync(UpdatePasswordRequest request, Guid userId);
    Task LogoutAsync(Guid userId, Guid sessionId);
    Task LogoutAllAccountsAsync(Guid userId);
}
