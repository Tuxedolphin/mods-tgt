using System.Net;
using System.Net.Http.Json;
using Backend.DTOs;
using Backend.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using SkiaSharp;

namespace Backend.Tests.Integration;

public class ProfileFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private static ByteArrayContent SquarePng()
    {
        using var bitmap = new SKBitmap(64, 64);
        bitmap.Erase(SKColors.Coral);
        using var image = SKImage.FromBitmap(bitmap);
        return new ByteArrayContent(image.Encode(SKEncodedImageFormat.Png, 100).ToArray());
    }

    private async Task<HttpResponseMessage> UploadAvatarAsync(string token)
    {
        var request = ApiFactory.Authorised(HttpMethod.Put, "/profile/avatar", token);
        request.Content = new MultipartFormDataContent { { SquarePng(), "file", "avatar.png" } };
        return await _client.SendAsync(request);
    }

    private async Task<string?> AvatarUrlAsync(string token)
    {
        var me = await _client.SendAsync(
            ApiFactory.Authorised(HttpMethod.Get, "/profile/me", token)
        );
        var json = await me.Content.ReadFromJsonAsync<Dictionary<string, object?>>();
        return json!["avatarUrl"]?.ToString();
    }

    [Fact]
    public async Task UploadAvatar_IsServedFromDisk()
    {
        var tokens = await factory.RegisterConfirmAndLoginAsync(_client, NewEmail());

        (await UploadAvatarAsync(tokens.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var url = await AvatarUrlAsync(tokens.AccessToken);

        url.ShouldNotBeNull();
        url.ShouldStartWith($"{ApiFactory.ApiUrl}/avatars/");
        var image = await _client.GetAsync(new Uri(url).PathAndQuery);
        image.StatusCode.ShouldBe(HttpStatusCode.OK);
        image.Content.Headers.ContentType!.MediaType.ShouldBe("image/webp");
        image.Headers.CacheControl!.MaxAge.ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteAvatar_RemovesFile()
    {
        var tokens = await factory.RegisterConfirmAndLoginAsync(_client, NewEmail());
        await UploadAvatarAsync(tokens.AccessToken);
        var url = (await AvatarUrlAsync(tokens.AccessToken))!;

        var delete = await _client.SendAsync(
            ApiFactory.Authorised(HttpMethod.Delete, "/profile/avatar", tokens.AccessToken)
        );

        delete.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await AvatarUrlAsync(tokens.AccessToken)).ShouldBeNull();
        (await _client.GetAsync(new Uri(url).PathAndQuery)).StatusCode.ShouldBe(
            HttpStatusCode.NotFound
        );
    }

    [Fact]
    public async Task StaticFiles_DoNotExposeDatabaseOrKeys()
    {
        await factory.RegisterConfirmAndLoginAsync(_client, NewEmail());

        foreach (var path in new[] { "/mod-together.db", "/avatars/../mod-together.db", "/keys/" })
            (await _client.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteAccount_RemovesUserButKeepsCopiesOthersMade()
    {
        var email = NewEmail();
        var tokens = await factory.RegisterConfirmAndLoginAsync(_client, email);
        await UploadAvatarAsync(tokens.AccessToken);
        var userId = await factory.WithDbAsync(db =>
            db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync()
        );

        var otherEmail = NewEmail();
        await factory.RegisterConfirmAndLoginAsync(_client, otherEmail);
        var otherId = await factory.WithDbAsync(db =>
            db.Users.Where(u => u.Email == otherEmail).Select(u => u.Id).SingleAsync()
        );
        var ownedRoom = Guid.NewGuid();
        var otherRoom = Guid.NewGuid();
        var copyInOtherRoom = Guid.NewGuid();
        await factory.WithDbAsync(async db =>
        {
            db.Rooms.AddRange(new Room { Id = ownedRoom }, new Room { Id = otherRoom });
            db.Timetables.AddRange(
                NewTimetable(ownedRoom, userId, ownedRoom),
                NewTimetable(otherRoom, otherId, otherRoom),
                NewTimetable(copyInOtherRoom, userId, otherRoom)
            );
            db.RoomMembers.Add(
                new RoomMember { RoomId = otherRoom, UserId = userId, Role = RoomRole.Editor }
            );
            return await db.SaveChangesAsync();
        });

        var delete = await _client.SendAsync(
            ApiFactory.Authorised(HttpMethod.Delete, "/profile/me", tokens.AccessToken)
        );

        delete.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await factory.WithDbAsync(async db =>
        {
            (await db.Users.AnyAsync(u => u.Id == userId)).ShouldBeFalse();
            (await db.Profiles.AnyAsync(p => p.Id == userId)).ShouldBeFalse();
            (await db.RefreshTokens.AnyAsync(t => t.UserId == userId)).ShouldBeFalse();
            (await db.RoomMembers.AnyAsync(m => m.UserId == userId)).ShouldBeFalse();
            (await db.Rooms.AnyAsync(r => r.Id == ownedRoom)).ShouldBeFalse();
            (await db.Timetables.SingleAsync(t => t.Id == copyInOtherRoom)).UserId.ShouldBeNull();
            return 0;
        });
        Directory.Exists(Path.Combine(factory.DataDirectory, "avatars", userId.ToString()))
            .ShouldBeFalse();
        (
            await _client.SendAsync(
                ApiFactory.Authorised(HttpMethod.Get, "/profile/me", tokens.AccessToken)
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static Timetable NewTimetable(Guid id, Guid userId, Guid roomId) =>
        new()
        {
            Id = id,
            UserId = userId,
            RoomId = roomId,
            Name = "Test",
            Semester = 1,
            AcademicYear = "2026-2027",
            MetaData = [],
            CreatedAt = DateTime.UtcNow,
        };
}
