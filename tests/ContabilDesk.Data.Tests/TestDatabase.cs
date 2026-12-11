using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Tests;

public sealed class TestDatabase : IAsyncDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"contabildesk-test-{Guid.NewGuid():N}.db");

    private TestDatabase()
    {
        var options = new DbContextOptionsBuilder<ContabilDeskContext>()
            .UseSqlite($"Data Source={_path}")
            .Options;

        ContextFactory = new FixedContextFactory(options);
    }

    public IDbContextFactory<ContabilDeskContext> ContextFactory { get; }

    public static async Task<TestDatabase> CreateAsync()
    {
        var database = new TestDatabase();
        await DatabaseInitializer.InitializeAsync(database.ContextFactory, database._path);
        return database;
    }

    public ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
        return ValueTask.CompletedTask;
    }

    private sealed class FixedContextFactory(DbContextOptions<ContabilDeskContext> options) : IDbContextFactory<ContabilDeskContext>
    {
        public ContabilDeskContext CreateDbContext() => new(options);
    }
}
