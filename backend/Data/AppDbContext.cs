using System.Text.Json;
using Backend.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Backend.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityUserContext<AppUser, Guid>(options)
{
    public DbSet<Timetable> Timetables { get; set; } = null!;
    public DbSet<Profile> Profiles { get; set; } = null!;
    public DbSet<Room> Rooms { get; set; } = null!;
    public DbSet<RoomMember> RoomMembers { get; set; } = null!;
    public DbSet<KeptTime> KeptTimes { get; set; } = null!;
    public DbSet<OptimiserPreference> OptimiserPreferences { get; set; } = null!;
    public DbSet<OptimiserResult> OptimiserResults { get; set; } = null!;
    public DbSet<RefreshToken> RefreshTokens { get; set; } = null!;

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ==== Users ====
        modelBuilder.Entity<AppUser>().ToTable("Users");
        modelBuilder.Entity<IdentityUserClaim<Guid>>().ToTable("UserClaims");
        modelBuilder.Entity<IdentityUserLogin<Guid>>().ToTable("UserLogins");
        modelBuilder.Entity<IdentityUserToken<Guid>>().ToTable("UserTokens");

        // ==== Profiles ====
        modelBuilder.Entity<Profile>().ToTable("Profiles");
        modelBuilder
            .Entity<Profile>()
            .HasOne<AppUser>()
            .WithOne()
            .HasForeignKey<Profile>(p => p.Id)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<RefreshToken>().ToTable("RefreshTokens");
        modelBuilder.Entity<RefreshToken>().HasIndex(t => t.TokenHash).IsUnique();
        modelBuilder.Entity<RefreshToken>().HasIndex(t => t.SessionId);
        modelBuilder
            .Entity<RefreshToken>()
            .HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // ==== Timetables ====
        modelBuilder.Entity<Timetable>().ToTable("TimeTables");
        modelBuilder
            .Entity<Timetable>()
            .HasOne<Profile>()
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<Timetable>().OwnsMany(t => t.MetaData, builder => builder.ToJson());
        modelBuilder
            .Entity<Timetable>()
            .Property(t => t.CreatedAt)
            .ValueGeneratedOnAdd()
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        modelBuilder
            .Entity<Timetable>()
            .HasOne(t => t.OriginalTimetable)
            .WithMany()
            .HasForeignKey(t => t.OriginalTimetableId)
            .OnDelete(DeleteBehavior.SetNull);

        // ==== Rooms ====
        modelBuilder.Entity<Room>().ToTable("Rooms");
        modelBuilder.Entity<Room>().Property(r => r.Visibility).HasConversion<string>();

        // ==== RoomMembers ====
        modelBuilder.Entity<RoomMember>().ToTable("RoomMembers");
        modelBuilder.Entity<RoomMember>().HasKey(m => new { m.RoomId, m.UserId });

        modelBuilder.Entity<RoomMember>().Property(m => m.Role).HasConversion<string>();
        modelBuilder
            .Entity<RoomMember>()
            .HasOne(m => m.Room)
            .WithMany()
            .HasForeignKey(m => m.RoomId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder
            .Entity<RoomMember>()
            .HasOne<Profile>()
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // ==== Kept times ====
        modelBuilder.Entity<KeptTime>().ToTable("KeptTimes");
        modelBuilder.Entity<KeptTime>().Property(k => k.Kind).HasConversion<string>();
        modelBuilder.Entity<KeptTime>().Property(k => k.Day).HasConversion<string>();
        modelBuilder
            .Entity<KeptTime>()
            .HasOne<Room>()
            .WithMany()
            .HasForeignKey(k => k.RoomId)
            .OnDelete(DeleteBehavior.Cascade);

        // ==== Optimiser ====
        modelBuilder.Entity<OptimiserPreference>().ToTable("OptimiserPreferences");
        modelBuilder.Entity<OptimiserPreference>().HasKey(p => new { p.UserId, p.RoomId });
        modelBuilder
            .Entity<OptimiserPreference>()
            .Property(p => p.Payload)
            .HasConversion(
                p => JsonSerializer.Serialize(p, JsonSerializerOptions.Default),
                json => JsonSerializer.Deserialize<PreferencePayload>(json, JsonSerializerOptions.Default)!
            );
        modelBuilder
            .Entity<OptimiserPreference>()
            .HasOne<Profile>()
            .WithMany()
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder
            .Entity<OptimiserPreference>()
            .HasOne<Room>()
            .WithMany()
            .HasForeignKey(p => p.RoomId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OptimiserResult>().ToTable("OptimiserResults");
        modelBuilder.Entity<OptimiserResult>().HasKey(r => r.RoomId);
        modelBuilder
            .Entity<OptimiserResult>()
            .HasOne<Room>()
            .WithOne()
            .HasForeignKey<OptimiserResult>(r => r.RoomId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
