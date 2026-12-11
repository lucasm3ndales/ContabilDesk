using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IDbContextFactory<ContabilDeskContext> contextFactory, string databasePath)
    {
        var directory = Path.GetDirectoryName(databasePath);

        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var context = await contextFactory.CreateDbContextAsync();
        await context.Database.MigrateAsync();
    }
}
