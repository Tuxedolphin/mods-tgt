using Backend.DTOs;
using Backend.Models;
using Backend.Services.Import;
using Backend.Settings;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Backend.Tests.Services;

[Collection(nameof(ServiceTestCollection))]
public class SupabaseImporterTests(DatabaseFixture db) : IAsyncLifetime
{
    private const string Alice = "5b20f871-4613-44c3-b698-1b0652f6540b";
    private const string Bob = "aa330d5b-8aae-471d-9490-5852b1840de0";
    private const string Deleted = "0d2f5d7c-1111-4c3b-9a65-5f2f3c4d5e6f";
    private const string NoProfile = "9c1e2d3f-2222-4a5b-8c6d-7e8f9a0b1c2d";
    private const string Room = "d12ae8b1-122e-4bf2-a4ac-7b9a2cfc8b06";
    private const string Copy = "e33c1d2a-7a5e-4d6f-8b9c-0a1b2c3d4e5f";

    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        $"mod-together-import-{Guid.NewGuid():N}"
    );

    public async Task InitializeAsync()
    {
        await db.ResetAsync();
        Directory.CreateDirectory(Path.Combine(_directory, "export", "avatars", Bob));
        await File.WriteAllBytesAsync(
            Path.Combine(_directory, "export", "avatars", Bob, "avatar.webp"),
            [1, 2, 3]
        );

        await Write(
            "users.csv",
            "id,email,encrypted_password,email_confirmed_at,created_at,deleted_at",
            $"{Alice},alice@example.com,$2a$10$abcdefghijklmnopqrstuuJ1Y5uZQ0pZb0hO0yqz6vWwWm0n1nK3e,2026-05-27 16:32:20.123456+00,2026-05-27 16:30:00.5+00,",
            $"{Bob},bob@example.com,$2a$10$abcdefghijklmnopqrstuuJ1Y5uZQ0pZb0hO0yqz6vWwWm0n1nK3e,,2026-06-01 08:00:00+00,",
            $"{NoProfile},noprofile@example.com,$2a$10$x,2026-05-01 00:00:00+00,2026-05-01 00:00:00+00,",
            $"{Deleted},gone@example.com,$2a$10$x,2026-05-01 00:00:00+00,2026-05-01 00:00:00+00,2026-06-01 00:00:00+00"
        );
        await Write(
            "Profiles.csv",
            "Id,Username,Handle,AvatarUpdatedAt,Colour,DefaultTheme",
            $"{Alice},Alice,alice,,#ff0000,dark",
            $"{Bob},,,2026-07-01 10:00:00+00,,",
            $"{Deleted},Gone,gone,,,"
        );
        await Write("Rooms.csv", "Id,Visibility", $"{Room},PublicView");
        await Write(
            "TimeTables.csv",
            "Id,UserId,Name,Semester,AcademicYear,MetaData,CreatedAt,OriginalTimetableId,RoomId",
            $"{Room},{Alice},\"Sem 1, main\",1,2026-2027,\"[{{\"\"Colour\"\": \"\"#123456\"\", \"\"LessonNo\"\": \"\"01\"\", \"\"LessonType\"\": \"\"Lecture\"\", \"\"ModuleCode\"\": \"\"CS2103\"\"}}]\",2026-08-03 03:25:38.918474+00,,{Room}",
            $"{Copy},{Deleted},Copy,1,2026-2027,[],2026-08-04 00:00:00+00,{Room},{Room}"
        );
        await Write(
            "RoomMembers.csv",
            "RoomId,UserId,Role",
            $"{Room},{Bob},Editor",
            $"{Room},{NoProfile},Viewer",
            $"{Room},{Deleted},Viewer"
        );
    }

    public Task DisposeAsync()
    {
        Directory.Delete(_directory, recursive: true);
        return Task.CompletedTask;
    }

    private Task Write(string file, params string[] lines) =>
        File.WriteAllLinesAsync(Path.Combine(_directory, "export", file), lines);

    private SupabaseImporter CreateImporter(Backend.Data.AppDbContext context) =>
        new(
            context,
            new UpperInvariantLookupNormalizer(),
            Options.Create(new AppSettings { DataDirectory = Path.Combine(_directory, "data") }),
            NullLogger<SupabaseImporter>.Instance
        );

    [Fact]
    public async Task Import_ReproducesSupabaseData()
    {
        await using var context = db.CreateContext();

        var summary = await CreateImporter(context).ImportAsync(Path.Combine(_directory, "export"));

        summary.ShouldBe(new ImportSummary(3, 3, 1, 2, 2, 1));
        context.ChangeTracker.Clear();

        var alice = await context.Users.SingleAsync(u => u.Id == Guid.Parse(Alice));
        alice.NormalizedEmail.ShouldBe("ALICE@EXAMPLE.COM");
        alice.NormalizedUserName.ShouldBe("ALICE@EXAMPLE.COM");
        alice.EmailConfirmed.ShouldBeTrue();
        alice.PasswordHash.ShouldStartWith("$2a$");
        alice.LockoutEnabled.ShouldBeFalse();
        alice.SecurityStamp.ShouldNotBeNullOrEmpty();
        alice.CreatedAt.ShouldBe(new DateTime(2026, 5, 27, 16, 30, 0, 500, DateTimeKind.Utc));

        (await context.Users.SingleAsync(u => u.Id == Guid.Parse(Bob))).EmailConfirmed.ShouldBeFalse();
        (await context.Users.AnyAsync(u => u.Id == Guid.Parse(Deleted))).ShouldBeFalse();

        var bobProfile = await context.Profiles.SingleAsync(p => p.Id == Guid.Parse(Bob));
        bobProfile.Username.ShouldBeNull();
        bobProfile.AvatarUpdatedAt.ShouldBe(new DateTime(2026, 7, 1, 10, 0, 0, DateTimeKind.Utc));
        File.Exists(Path.Combine(_directory, "data", "avatars", Bob, "avatar.webp")).ShouldBeTrue();

        (await context.Rooms.SingleAsync()).Visibility.ShouldBe(Visibility.PublicView);

        var main = await context.Timetables.SingleAsync(t => t.Id == Guid.Parse(Room));
        main.Name.ShouldBe("Sem 1, main");
        main.MetaData.Single().ModuleCode.ShouldBe("CS2103");
        main.CreatedAt.ShouldBe(new DateTime(2026, 8, 3, 3, 25, 38, DateTimeKind.Utc).AddTicks(9184740));

        var copy = await context.Timetables.SingleAsync(t => t.Id == Guid.Parse(Copy));
        copy.UserId.ShouldBeNull();
        copy.OriginalTimetableId.ShouldBe(Guid.Parse(Room));

        (await context.RoomMembers.SingleAsync(m => m.UserId == Guid.Parse(Bob))).Role.ShouldBe(RoomRole.Editor);
        (await context.Profiles.SingleAsync(p => p.Id == Guid.Parse(NoProfile))).Handle.ShouldBeNull();
    }

    [Fact]
    public async Task Import_ImportedUsersAreFoundByUserManagerLookups()
    {
        await using var context = db.CreateContext();
        await CreateImporter(context).ImportAsync(Path.Combine(_directory, "export"));

        var normalizer = new UpperInvariantLookupNormalizer();
        (await context.Users.AnyAsync(u => u.NormalizedEmail == normalizer.NormalizeEmail("Alice@Example.com")))
            .ShouldBeTrue();
    }

    [Fact]
    public async Task Import_IntoDatabaseWithUsers_Refuses()
    {
        await using var context = db.CreateContext();
        await context.SeedProfileAsync();

        await Should.ThrowAsync<InvalidOperationException>(() =>
            CreateImporter(context).ImportAsync(Path.Combine(_directory, "export"))
        );
    }

    [Fact]
    public async Task Import_ProfileWithMissingAvatarFile_ClearsAvatar()
    {
        File.Delete(Path.Combine(_directory, "export", "avatars", Bob, "avatar.webp"));
        await using var context = db.CreateContext();

        var summary = await CreateImporter(context).ImportAsync(Path.Combine(_directory, "export"));

        summary.Avatars.ShouldBe(0);
        context.ChangeTracker.Clear();
        (await context.Profiles.SingleAsync(p => p.Id == Guid.Parse(Bob))).AvatarUpdatedAt.ShouldBeNull();
    }
}
