using System.Globalization;
using System.Text.Json;
using Backend.Data;
using Backend.DTOs;
using Backend.Models;
using Backend.Services.Storage;
using Backend.Settings;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.VisualBasic.FileIO;

namespace Backend.Services.Import;

public record ImportSummary(int Users, int Profiles, int Rooms, int Timetables, int RoomMembers, int Avatars);

// Reads the CSVs produced by docs/self-hosting.md "Export from Supabase"
/// <summary>
/// One-off import of the CSV and avatar export made by <c>scripts/export-supabase.sh</c> into an
/// empty database. Supabase password hashes are kept and upgraded on each user's next sign-in.
/// </summary>
public class SupabaseImporter(
    AppDbContext context,
    ILookupNormalizer normalizer,
    IOptions<AppSettings> settings,
    ILogger<SupabaseImporter> logger
)
{
    public async Task<ImportSummary> ImportAsync(string directory)
    {
        if (await context.Users.AnyAsync())
            throw new InvalidOperationException("Database already has users, refusing to import.");

        var users = ReadCsv(directory, "users.csv")
            .Where(r => Empty(r["deleted_at"]) && !Empty(r["email"]))
            .Select(r => new AppUser
            {
                Id = Guid.Parse(r["id"]),
                UserName = r["email"],
                NormalizedUserName = normalizer.NormalizeName(r["email"]),
                Email = r["email"],
                NormalizedEmail = normalizer.NormalizeEmail(r["email"]),
                EmailConfirmed = !Empty(r["email_confirmed_at"]),
                PasswordHash = Empty(r["encrypted_password"]) ? null : r["encrypted_password"],
                SecurityStamp = Guid.NewGuid().ToString("N"),
                ConcurrencyStamp = Guid.NewGuid().ToString(),
                LockoutEnabled = false,
                CreatedAt = ParseUtc(r["created_at"]),
            })
            .ToList();
        var userIds = users.Select(u => u.Id).ToHashSet();

        var profiles = ReadCsv(directory, "Profiles.csv")
            .Where(r => userIds.Contains(Guid.Parse(r["Id"])))
            .Select(r => new Profile
            {
                Id = Guid.Parse(r["Id"]),
                Username = NullIfEmpty(r["Username"]),
                Handle = NullIfEmpty(r["Handle"]),
                AvatarUpdatedAt = Empty(r["AvatarUpdatedAt"]) ? null : ParseUtc(r["AvatarUpdatedAt"]),
                Colour = NullIfEmpty(r["Colour"]),
                DefaultTheme = NullIfEmpty(r["DefaultTheme"]),
            })
            .ToList();
        var profileIds = profiles.Select(p => p.Id).ToHashSet();
        profiles.AddRange(
            users.Where(u => !profileIds.Contains(u.Id)).Select(u => new Profile { Id = u.Id })
        );

        var rooms = ReadCsv(directory, "Rooms.csv")
            .Select(r => new Room
            {
                Id = Guid.Parse(r["Id"]),
                Visibility = Enum.Parse<Visibility>(r["Visibility"]),
            })
            .ToList();
        var roomIds = rooms.Select(r => r.Id).ToHashSet();

        var timetableRows = ReadCsv(directory, "TimeTables.csv")
            .Where(r => roomIds.Contains(Guid.Parse(r["RoomId"])))
            .ToList();
        var timetables = timetableRows
            .Select(r => new Timetable
            {
                Id = Guid.Parse(r["Id"]),
                UserId = Guid.TryParse(r["UserId"], out var owner) && userIds.Contains(owner)
                    ? owner
                    : null,
                Name = r["Name"],
                Semester = int.Parse(r["Semester"], CultureInfo.InvariantCulture),
                AcademicYear = r["AcademicYear"],
                MetaData = Empty(r["MetaData"])
                    ? []
                    : JsonSerializer.Deserialize<List<TimetableModule>>(r["MetaData"]) ?? [],
                RoomId = Guid.Parse(r["RoomId"]),
                CreatedAt = ParseUtc(r["CreatedAt"]),
            })
            .ToList();
        var timetableIds = timetables.Select(t => t.Id).ToHashSet();

        var members = ReadCsv(directory, "RoomMembers.csv")
            .Select(r => new RoomMember
            {
                RoomId = Guid.Parse(r["RoomId"]),
                UserId = Guid.Parse(r["UserId"]),
                Role = Enum.Parse<RoomRole>(r["Role"]),
            })
            .Where(m => roomIds.Contains(m.RoomId) && userIds.Contains(m.UserId))
            .ToList();

        var avatars = CopyAvatars(directory, profiles);

        await using var transaction = await context.Database.BeginTransactionAsync();

        context.Users.AddRange(users);
        context.Profiles.AddRange(profiles);
        context.Rooms.AddRange(rooms);
        context.Timetables.AddRange(timetables);
        context.RoomMembers.AddRange(members);
        await context.SaveChangesAsync();

        // Copies point at other timetables, so link them once every row exists
        var timetablesById = timetables.ToDictionary(t => t.Id);
        foreach (var row in timetableRows)
        {
            if (Guid.TryParse(row["OriginalTimetableId"], out var original) && timetableIds.Contains(original))
                timetablesById[Guid.Parse(row["Id"])].OriginalTimetableId = original;
        }
        await context.SaveChangesAsync();

        await transaction.CommitAsync();

        var summary = new ImportSummary(
            users.Count,
            profiles.Count,
            rooms.Count,
            timetables.Count,
            members.Count,
            avatars
        );
        logger.LogInformation("Imported {Summary}", summary);

        return summary;
    }

    private int CopyAvatars(string directory, List<Profile> profiles)
    {
        var copied = 0;

        foreach (var profile in profiles.Where(p => p.AvatarUpdatedAt is not null))
        {
            var source = Path.Combine(directory, "avatars", profile.Id.ToString(), LocalAvatarStorage.FileName);
            if (!File.Exists(source))
            {
                logger.LogWarning("Avatar missing for {UserId}, clearing it", profile.Id);
                profile.AvatarUpdatedAt = null;
                continue;
            }

            var target = Path.Combine(settings.Value.AvatarDirectory, profile.Id.ToString());
            Directory.CreateDirectory(target);
            File.Copy(source, Path.Combine(target, LocalAvatarStorage.FileName), overwrite: true);
            copied++;
        }

        return copied;
    }

    private static List<Dictionary<string, string>> ReadCsv(string directory, string file)
    {
        using var parser = new TextFieldParser(Path.Combine(directory, file))
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = false,
        };
        parser.SetDelimiters(",");

        var header = parser.ReadFields() ?? throw new InvalidDataException($"{file} is empty");
        var rows = new List<Dictionary<string, string>>();

        while (!parser.EndOfData)
        {
            var fields = parser.ReadFields() ?? [];
            rows.Add(header.Zip(fields).ToDictionary(p => p.First, p => p.Second));
        }

        return rows;
    }

    private static DateTime ParseUtc(string value) =>
        DateTime.Parse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal
        );

    private static bool Empty(string? value) => string.IsNullOrEmpty(value);

    private static string? NullIfEmpty(string value) => Empty(value) ? null : value;
}
