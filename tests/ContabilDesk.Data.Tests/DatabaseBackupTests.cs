using AwesomeAssertions;
using Microsoft.Data.Sqlite;

namespace ContabilDesk.Data.Tests;

public sealed class DatabaseBackupTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-backup-{Guid.NewGuid():N}");
    private readonly string _database;

    public DatabaseBackupTests()
    {
        Directory.CreateDirectory(_folder);
        _database = Path.Combine(_folder, "contabildesk.db");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    private sealed class Day(int day) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, day, 12, 0, 0, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private void Execute(string path, string command)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using var query = connection.CreateCommand();
        query.CommandText = command;
        query.ExecuteNonQuery();
    }

    private long Count(string path)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using var query = connection.CreateCommand();
        query.CommandText = "SELECT COUNT(*) FROM Items";
        return (long)query.ExecuteScalar()!;
    }

    [Fact]
    public async Task Create_CopiesTheDatabaseOncePerDay()
    {
        Execute(_database, "CREATE TABLE Items (Id INTEGER); INSERT INTO Items VALUES (1)");

        var first = await DatabaseBackup.CreateAsync(_database, new Day(1));
        Execute(_database, "INSERT INTO Items VALUES (2)");
        var second = await DatabaseBackup.CreateAsync(_database, new Day(1));

        Path.GetFileName(first).Should().Be("contabildesk-2026-12-01.db");
        second.Should().BeNull();
        Count(first!).Should().Be(1);
    }

    [Fact]
    public async Task Create_DoesNothingBeforeThereIsADatabase()
    {
        (await DatabaseBackup.CreateAsync(_database, new Day(1))).Should().BeNull();
        Directory.Exists(DatabaseBackup.Folder(_database)).Should().BeFalse();
    }

    [Fact]
    public async Task Create_KeepsOnlyTheMostRecentCopies()
    {
        Execute(_database, "CREATE TABLE Items (Id INTEGER)");
        var folder = DatabaseBackup.Folder(_database);
        Directory.CreateDirectory(folder);

        foreach (var number in Enumerable.Range(1, DatabaseBackup.KeptFiles))
        {
            File.WriteAllText(Path.Combine(folder, $"contabildesk-2026-10-{number:00}.db"), "antigo");
        }

        await DatabaseBackup.CreateAsync(_database, new Day(1));

        Directory.GetFiles(folder).Should().HaveCount(DatabaseBackup.KeptFiles);
        File.Exists(Path.Combine(folder, "contabildesk-2026-10-01.db")).Should().BeFalse();
        File.Exists(Path.Combine(folder, "contabildesk-2026-12-01.db")).Should().BeTrue();
    }
}
