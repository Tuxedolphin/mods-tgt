using System.Security.Claims;
using Backend.Services.Auth;

namespace Backend.Infrastructure;

public static class ClaimsHelper
{
    public const string SessionIdClaim = "session_id";

    public static Guid GetUserId(ClaimsPrincipal User) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            ? userId
            : throw AuthErrors.NotAuthenticated();

    public static Guid GetSessionId(ClaimsPrincipal User) =>
        Guid.TryParse(User.FindFirstValue(SessionIdClaim), out var sessionId)
            ? sessionId
            : throw AuthErrors.NotAuthenticated();
}
