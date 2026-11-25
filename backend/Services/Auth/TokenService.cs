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

public interface ITokenService
{
    Task<AuthResponse> CreateSessionAsync(AppUser user);
    Task<AuthResponse> RefreshAsync(string refreshToken);
    Task<bool> IsSessionActiveAsync(Guid sessionId);
    Task RevokeSessionAsync(Guid userId, Guid sessionId);
    Task RevokeAllSessionsAsync(Guid userId);
}

public class TokenService(AppDbContext context, IOptions<JwtSettings> jwt, TimeProvider time)
    : ITokenService
{
    private readonly AppDbContext _context = context;
    private readonly JwtSettings _jwt = jwt.Value;
    private readonly TimeProvider _time = time;

    public static SymmetricSecurityKey CreateSigningKey(string signingKey) =>
        new(Encoding.UTF8.GetBytes(signingKey));

    public Task<AuthResponse> CreateSessionAsync(AppUser user) =>
        IssueAsync(user, Guid.NewGuid());

    public async Task<AuthResponse> RefreshAsync(string refreshToken)
    {
        var hash = Hash(refreshToken);
        var stored =
            await _context.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == hash)
            ?? throw AuthErrors.SessionExpired("refresh_token_not_found");

        var now = Now;
        var rotated = await _context
            .RefreshTokens.Where(t => t.Id == stored.Id && t.RevokedAt == null && t.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now));

        if (rotated == 0)
        {
            if (stored.RevokedAt is not null)
            {
                await RevokeSessionAsync(stored.UserId, stored.SessionId);
                throw AuthErrors.SessionExpired("refresh_token_already_used");
            }

            throw AuthErrors.SessionExpired();
        }

        var user =
            await _context.Users.FindAsync(stored.UserId)
            ?? throw AuthErrors.SessionExpired("session_not_found");

        return await IssueAsync(user, stored.SessionId);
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

    public async Task RevokeAllSessionsAsync(Guid userId)
    {
        var now = Now;
        await _context
            .RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now));
    }

    private async Task<AuthResponse> IssueAsync(AppUser user, Guid sessionId)
    {
        var now = Now;
        var refreshToken = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

        _context.RefreshTokens.Add(
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                SessionId = sessionId,
                TokenHash = Hash(refreshToken),
                CreatedAt = now,
                ExpiresAt = now.AddDays(_jwt.RefreshTokenDays),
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

        return new AuthResponse
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            ExpiresIn = (long)expiresIn.TotalSeconds,
            TokenType = "bearer",
        };
    }

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
