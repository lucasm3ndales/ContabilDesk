using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Repositories;

public sealed class NotificationRepository(IDbContextFactory<ContabilDeskContext> contextFactory) : INotificationRepository
{
    public async Task<IReadOnlyList<Notification>> ListAsync(int limit)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        return await context.Notifications
            .AsNoTracking()
            .OrderByDescending(notification => notification.Id)
            .Take(limit)
            .ToListAsync();
    }

    public async Task AddAsync(Notification notification, int capacity)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        context.Notifications.Add(notification);
        await context.SaveChangesAsync();

        var oldestKept = await context.Notifications
            .OrderByDescending(item => item.Id)
            .Skip(capacity - 1)
            .Select(item => item.Id)
            .FirstOrDefaultAsync();

        if (oldestKept > 0)
        {
            await context.Notifications.Where(item => item.Id < oldestKept).ExecuteDeleteAsync();
        }
    }

    public async Task MarkReadAsync(int id)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        await context.Notifications.Where(item => item.Id == id).ExecuteUpdateAsync(setters => setters.SetProperty(item => item.IsRead, true));
    }

    public async Task MarkAllReadAsync()
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        await context.Notifications.Where(item => !item.IsRead).ExecuteUpdateAsync(setters => setters.SetProperty(item => item.IsRead, true));
    }

    public async Task ClearAsync()
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        await context.Notifications.ExecuteDeleteAsync();
    }
}
