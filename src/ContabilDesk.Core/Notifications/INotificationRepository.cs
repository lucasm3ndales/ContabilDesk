using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Notifications;

public interface INotificationRepository
{
    Task<IReadOnlyList<Notification>> ListAsync(int limit);

    Task AddAsync(Notification notification, int capacity);

    Task MarkReadAsync(int id);

    Task MarkAllReadAsync();

    Task ClearAsync();
}
