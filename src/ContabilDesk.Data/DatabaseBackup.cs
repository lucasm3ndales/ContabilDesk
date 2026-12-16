using Microsoft.Data.Sqlite;

namespace ContabilDesk.Data;

public static class DatabaseBackup
{
    public const int KeptFiles = 30;

    private const string Prefix = "contabildesk-";

    public static string Folder(string databasePath) => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(databasePath))!, "backups");

    public static async Task<string?> CreateAsync(string databasePath, TimeProvider timeProvider)
    {
        if (!File.Exists(databasePath))
        {
            return null;
        }

        var folder = Folder(databasePath);
        var target = Path.Combine(folder, $"{Prefix}{timeProvider.GetLocalNow():yyyy-MM-dd}.db");

        if (File.Exists(target))
        {
            return null;
        }

        Directory.CreateDirectory(folder);
        var temporary = target + ".tmp";
        File.Delete(temporary);

        await using (var connection = new SqliteConnection($"Data Source={databasePath};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "VACUUM INTO $target";
            command.Parameters.AddWithValue("$target", temporary);
            await command.ExecuteNonQueryAsync();
        }

        File.Move(temporary, target);

        foreach (var old in Directory.GetFiles(folder, $"{Prefix}*.db").Order(StringComparer.Ordinal).SkipLast(KeptFiles))
        {
            File.Delete(old);
        }

        return target;
    }
}
