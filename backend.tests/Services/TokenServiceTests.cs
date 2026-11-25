using Backend.Exceptions;
using Backend.Services.Auth;
using Backend.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace Backend.Tests.Services;

[Collection(nameof(ServiceTestCollection))]
public class TokenServiceTests(DatabaseFixture db) : IAsyncLifetime
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);

    public Task InitializeAsync() => db.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private TokenService CreateService(Backend.Data.AppDbContext context) =>
        new(
            context,
            Options.Create(new JwtSettings { SigningKey = new string('k', 48) }),
            _time
        );

    [Fact]
    public async Task Refresh_ReplayWithinReuseWindow_KeepsSession()
    {
        await using var context = db.CreateContext();
        var service = CreateService(context);
        var user = await context.Users.FindAsync(await context.SeedProfileAsync());
        var session = await service.CreateSessionAsync(user!);

        await service.RefreshAsync(session.RefreshToken);
        _time.Advance(TimeSpan.FromSeconds(5));
        var replayed = await service.RefreshAsync(session.RefreshToken);

        (await service.RefreshAsync(replayed.RefreshToken)).AccessToken.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task Refresh_ReplayAfterReuseWindow_RevokesWholeSession()
    {
        await using var context = db.CreateContext();
        var service = CreateService(context);
        var user = await context.Users.FindAsync(await context.SeedProfileAsync());
        var session = await service.CreateSessionAsync(user!);
        var rotated = await service.RefreshAsync(session.RefreshToken);

        _time.Advance(TimeSpan.FromSeconds(11));
        var replay = await Should.ThrowAsync<AuthException>(() =>
            service.RefreshAsync(session.RefreshToken)
        );

        replay.ErrorCode.ShouldBe("refresh_token_already_used");
        await Should.ThrowAsync<AuthException>(() => service.RefreshAsync(rotated.RefreshToken));
        (await context.RefreshTokens.AnyAsync(t => t.RevokedAt == null)).ShouldBeFalse();
    }
}
