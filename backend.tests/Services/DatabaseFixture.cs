using Backend.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Backend.Tests.Services;

public class DatabaseFixture : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private List<string> _tables = [];

    public AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();

        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        _tables = await context
            .Database.SqlQueryRaw<string>(
                "SELECT name AS Value FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' AND name <> '__EFMigrationsHistory' AND name <> '__EFMigrationsLock'"
            )
            .ToListAsync();
    }

    public async Task ResetAsync()
    {
        await using var command = _connection.CreateCommand();
        command.CommandText =
            "PRAGMA foreign_keys = OFF;"
            + string.Concat(_tables.Select(t => $"DELETE FROM \"{t}\";"))
            + "PRAGMA foreign_keys = ON;";
        await command.ExecuteNonQueryAsync();
    }

    public async Task DisposeAsync() => await _connection.DisposeAsync();
}
