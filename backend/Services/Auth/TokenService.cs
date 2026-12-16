using System.Security.Cryptography;
using System.Text;
using Backend.Data;
using Backend.DTOs;
using Backend.Infrastructure;
using Backend.Models;
using Backend.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Backend.Services.Auth;

/// <summary>
/// Issues access tokens and rotating refresh tokens. Every sign-in starts a session; each refresh
/// revokes the presented token and issues a new one in the same session.
/// </summary>
public interface ITokenService
{
    Task<SessionTokens> CreateSessionAsync(AppUser user);

    /// <summary>
    /// Exchanges a refresh token for a new pair. Presenting an already rotated token outside the
    /// short reuse window revokes the whole session, since it suggests the token was stolen.
    /// </summary>
    /// <exception cref="AuthException">The token is unknown, expired or reused.</exception>
    Task<SessionTokens> RefreshAsync(string refreshToken);

    Task<bool> IsSessionActiveAsync(Guid sessionId);
    Task RevokeSessionAsync(Guid userId, Guid sessionId);

    /// <summary>Signs the user out everywhere, optionally keeping <paramref name="exceptSessionId"/>.</summary>
    Task RevokeAllSessionsAsync(Guid userId, Guid? exceptSessionId = null);
}

public class TokenService(AppDbContext context, IOptions<JwtSettings> jwt, TimeProvider time)
    : ITokenService
{
    private readonly AppDbContext _context = context;
    private readonly JwtSettings _jwt = jwt.Value;
    private readonly TimeProvider _time = time;

    public static SymmetricSecurityKey CreateSigningKey(string signingKey) =>
        new(Encoding.UTF8.GetBytes(signingKey));

    public Task<SessionTokens> CreateSessionAsync(AppUser user) =>
        IssueAsync(user, Guid.NewGuid());

    public async Task<SessionTokens> RefreshAsync(string refreshToken)
    {
        var hash = Hash(refreshToken);
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var stored =
            await _context.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == hash)
            ?? throw AuthErrors.SessionExpired("refresh_token_not_found");

        var now = Now;
        if (stored.ExpiresAt <= now)
            throw AuthErrors.SessionExpired();

        // Tabs refreshing at the same time all send the same token, so a just-rotated
        // token is still honoured briefly instead of being treated as stolen
        var withinReuseWindow =
            stored.RevokedAt is { } revokedAt
            && now - revokedAt <= TimeSpan.FromSeconds(_jwt.RefreshTokenReuseSeconds)
            && await IsSessionActiveAsync(stored.SessionId);

        if (stored.RevokedAt is not null && !withinReuseWindow)
        {
            await RevokeSessionAsync(stored.UserId, stored.SessionId);
            await transaction.CommitAsync();
            throw AuthErrors.SessionExpired("refresh_token_already_used");
        }

        if (stored.RevokedAt is null)
        {
            await _context
                .RefreshTokens.Where(t => t.Id == stored.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now));
        }

        var user =
            await _context.Users.FindAsync(stored.UserId)
            ?? throw AuthErrors.SessionExpired("session_not_found");

        var response = await IssueAsync(user, stored.SessionId);
        await transaction.CommitAsync();
        return response;
    }

    public Task<bool> IsSessionActiveAsync(Guid sessionId) =>
        _context.RefreshTokens.AnyAsync(t => t.SessionId == sessionId && t.RevokedAt == null);

    public async Task RevokeSessionAsync(Guid userId, Guid sessionId)
    {
        var now = Now;
        await _context
            .RefreshTokens.Where(t =>
                t.UserId == userId && t.SessionId == sessionId && t.RevokedAt == null
            )
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now));
    }

    public async Task RevokeAllSessionsAsync(Guid userId, Guid? exceptSessionId = null)
    {
        var now = Now;
        await _context
            .RefreshTokens.Where(t =>
                t.UserId == userId && t.RevokedAt == null && t.SessionId != exceptSessionId
            )
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now));
    }

    private async Task<SessionTokens> IssueAsync(AppUser user, Guid sessionId)
    {
        var now = Now;
        var refreshToken = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var refreshExpiresAt = now.AddDays(_jwt.RefreshTokenDays);

        _context.RefreshTokens.Add(
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                SessionId = sessionId,
                TokenHash = Hash(refreshToken),
                CreatedAt = now,
                ExpiresAt = refreshExpiresAt,
            }
        );
        await _context.SaveChangesAsync();

        var expiresIn = TimeSpan.FromMinutes(_jwt.AccessTokenMinutes);
        var accessToken = new JsonWebTokenHandler().CreateToken(
            new SecurityTokenDescriptor
            {
                Issuer = _jwt.Issuer,
                Audience = _jwt.Audience,
                IssuedAt = now,
                NotBefore = now,
                Expires = now.Add(expiresIn),
                Claims = new Dictionary<string, object>
                {
                    [JwtRegisteredClaimNames.Sub] = user.Id.ToString(),
                    [JwtRegisteredClaimNames.Email] = user.Email ?? string.Empty,
                    [ClaimsHelper.SessionIdClaim] = sessionId.ToString(),
                },
                SigningCredentials = new SigningCredentials(
                    CreateSigningKey(_jwt.SigningKey),
                    SecurityAlgorithms.HmacSha256
                ),
            }
        );

        return new SessionTokens
        {
            AccessToken = accessToken,
            ExpiresIn = (long)expiresIn.TotalSeconds,
            RefreshToken = refreshToken,
            RefreshTokenExpiresAt = refreshExpiresAt,
        };
    }

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
