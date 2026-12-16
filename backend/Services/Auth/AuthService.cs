using System.Text;
using Backend.Data;
using Backend.DTOs;
using Backend.Models;
using Backend.Services.Email;
using Backend.Settings;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Backend.Services.Auth;

public class AuthService(
    UserManager<AppUser> userManager,
    AppDbContext context,
    ITokenService tokenService,
    IEmailQueue emailQueue,
    EmailThrottle emailThrottle,
    IOptions<AppSettings> appSettings
) : IAuthService
{
    private const string RegistrationMessage =
        "Registration successful. Please check your email to confirm your account.";

    private readonly UserManager<AppUser> _userManager = userManager;
    private readonly AppDbContext _context = context;
    private readonly ITokenService _tokenService = tokenService;
    private readonly IEmailQueue _emailQueue = emailQueue;
    private readonly EmailThrottle _emailThrottle = emailThrottle;
    private readonly AppSettings _appSettings = appSettings.Value;
    private static string? s_dummyPasswordHash;

    public async Task<RegisterResponse> RegisterAsync(RegisterRequest request)
    {
        var email = request.Email.Trim();
        var existing = await _userManager.FindByEmailAsync(email);

        if (existing is not null)
        {
            // Hash anyway so the response takes as long as a real sign-up and does not reveal
            // that the address is registered
            _userManager.PasswordHasher.HashPassword(existing, request.Password);

            // Either sign-up could be someone else's, so neither password is trusted:
            // earlier links die and the inbox owner picks the password
            if (
                !existing.EmailConfirmed
                && _emailThrottle.TryAcquire(existing.Id, AuthEmailKind.Confirmation)
            )
            {
                await ThrowIfFailed(_userManager.UpdateSecurityStampAsync(existing));
                _emailQueue.Enqueue(
                    AuthEmails.FinishSignUp(existing.Email!, await PasswordLinkAsync(existing))
                );
            }

            return PendingConfirmation();
        }

        var user = new AppUser
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            Email = email,
        };

        await using (var transaction = await _context.Database.BeginTransactionAsync())
        {
            var result = await _userManager.CreateAsync(user, request.Password);

            if (result.Errors.Any(e => e.Code is "DuplicateUserName" or "DuplicateEmail"))
                return PendingConfirmation();

            if (!result.Succeeded)
                throw AuthErrors.FromIdentity(result);

            _context.Profiles.Add(new Profile { Id = user.Id });
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        _emailThrottle.TryAcquire(user.Id, AuthEmailKind.Confirmation);
        await SendConfirmationAsync(user);

        return PendingConfirmation();
    }

    public async Task<bool> ConfirmEmailAsync(Guid userId, string token)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null)
            return false;

        if (user.EmailConfirmed)
            return true;

        var result = await _userManager.ConfirmEmailAsync(user, token);
        return result.Succeeded;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email.Trim());

        if (user is null)
        {
            // Verify against a throwaway hash so unknown emails take as long as wrong passwords
            s_dummyPasswordHash ??= _userManager.PasswordHasher.HashPassword(
                new AppUser(),
                Guid.NewGuid().ToString()
            );
            _userManager.PasswordHasher.VerifyHashedPassword(
                new AppUser(),
                s_dummyPasswordHash,
                request.Password
            );
            throw AuthErrors.InvalidCredentials();
        }

        if (!await _userManager.CheckPasswordAsync(user, request.Password))
            throw AuthErrors.InvalidCredentials();

        if (!user.EmailConfirmed)
            throw AuthErrors.EmailNotConfirmed();

        return await _tokenService.CreateSessionAsync(user);
    }

    public Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request) =>
        _tokenService.RefreshAsync(request.RefreshToken);

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email.Trim());
        if (user?.Email is null || !_emailThrottle.TryAcquire(user.Id, AuthEmailKind.PasswordReset))
            return;

        _emailQueue.Enqueue(AuthEmails.ResetPassword(user.Email, await PasswordLinkAsync(user)));
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request)
    {
        var (userId, token) = DecodeResetToken(request.TokenHash);
        var user =
            await _userManager.FindByIdAsync(userId.ToString()) ?? throw AuthErrors.LinkExpired();

        await ThrowIfFailed(_userManager.ResetPasswordAsync(user, token, request.Password));

        if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            await ThrowIfFailed(_userManager.UpdateAsync(user));
        }

        await _tokenService.RevokeAllSessionsAsync(user.Id);
    }

    public async Task UpdatePasswordAsync(
        UpdatePasswordRequest request,
        Guid userId,
        Guid currentSessionId
    )
    {
        if (request.OldPassword == request.NewPassword)
            throw AuthErrors.SamePassword();

        var user =
            await _userManager.FindByIdAsync(userId.ToString())
            ?? throw AuthErrors.NotAuthenticated();

        await ThrowIfFailed(
            _userManager.ChangePasswordAsync(user, request.OldPassword, request.NewPassword)
        );
        await _tokenService.RevokeAllSessionsAsync(user.Id, exceptSessionId: currentSessionId);
    }

    public Task LogoutAsync(Guid userId, Guid sessionId) =>
        _tokenService.RevokeSessionAsync(userId, sessionId);

    public Task LogoutAllAccountsAsync(Guid userId) => _tokenService.RevokeAllSessionsAsync(userId);

    private async Task<string> PasswordLinkAsync(AppUser user)
    {
        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var tokenHash = Base64UrlEncoder.Encode(Encoding.UTF8.GetBytes($"{user.Id}:{token}"));
        return $"{_appSettings.FrontendUrl}/reset-password?token_hash={tokenHash}&type=recovery";
    }

    private async Task SendConfirmationAsync(AppUser user)
    {
        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var link =
            $"{_appSettings.PublicApiUrl}/auth/confirm-email"
            + $"?userId={user.Id}&token={Uri.EscapeDataString(token)}";

        _emailQueue.Enqueue(AuthEmails.ConfirmEmail(user.Email!, link));
    }

    private static (Guid UserId, string Token) DecodeResetToken(string tokenHash)
    {
        try
        {
            var decoded = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(tokenHash));
            var separator = decoded.IndexOf(':');

            if (separator > 0 && Guid.TryParse(decoded[..separator], out var userId))
                return (userId, decoded[(separator + 1)..]);
        }
        catch (FormatException) { }

        throw AuthErrors.LinkExpired();
    }

    private static async Task ThrowIfFailed(Task<IdentityResult> operation)
    {
        var result = await operation;
        if (!result.Succeeded)
            throw AuthErrors.FromIdentity(result);
    }

    private static RegisterResponse PendingConfirmation() =>
        new() { RequiresEmailConfirmation = true, Message = RegistrationMessage };
}
