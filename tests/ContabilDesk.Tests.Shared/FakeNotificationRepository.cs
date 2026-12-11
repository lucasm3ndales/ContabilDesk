using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;

namespace ContabilDesk.Tests.Shared;

public sealed class FakeNotificationRepository : INotificationRepository
{
    private readonly List<Notification> _stored = [];
    private int _nextId = 1;

    public Exception? FailWith { get; set; }

    public IReadOnlyList<Notification> Stored => _stored;

    public Task<IReadOnlyList<Notification>> ListAsync(int limit)
    {
        Throw();
        return Task.FromResult<IReadOnlyList<Notification>>(_stored.OrderByDescending(item => item.Id).Take(limit).Select(item => item.Clone()).ToList());
    }

    public Task AddAsync(Notification notification, int capacity)
    {
        Throw();
        notification.Id = _nextId++;
        _stored.Add(notification.Clone());
        _stored.RemoveAll(item => item.Id < _nextId - capacity);
        return Task.CompletedTask;
    }

    public Task MarkReadAsync(int id)
    {
        Throw();
        _stored.Where(item => item.Id == id).ToList().ForEach(item => item.IsRead = true);
        return Task.CompletedTask;
    }

    public Task MarkAllReadAsync()
    {
        Throw();
        _stored.ForEach(item => item.IsRead = true);
        return Task.CompletedTask;
    }

    public Task ClearAsync()
    {
        Throw();
        _stored.Clear();
        return Task.CompletedTask;
    }

    private void Throw()
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }
    }
}
