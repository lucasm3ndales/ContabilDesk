using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Settings;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Repositories;

public sealed class SettingStore(IDbContextFactory<ContabilDeskContext> contextFactory) : ISettingStore
{
    public async Task<string?> GetAsync(string key)
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        var setting = await context.Settings.AsNoTracking().FirstOrDefaultAsync(stored => stored.Key == key);
        return setting?.Value;
    }

    public async Task SetAsync(string key, string value)
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        var setting = await context.Settings.FirstOrDefaultAsync(stored => stored.Key == key);

        if (setting is null)
        {
            context.Settings.Add(new Setting { Key = key, Value = value });
        }
        else
        {
            setting.Value = value;
        }

        await context.SaveChangesAsync();
    }

    public async Task RemoveAsync(string key)
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        await context.Settings.Where(stored => stored.Key == key).ExecuteDeleteAsync();
    }
}
