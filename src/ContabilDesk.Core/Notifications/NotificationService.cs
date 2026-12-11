using System.Diagnostics;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Notifications;

public sealed class NotificationService(INotificationRepository repository, TimeProvider timeProvider)
{
    public const int Capacity = 200;
    public const int TitleMaxLength = 120;
    public const int MessageMaxLength = 500;

    public event Action<Notification, bool>? Published;

    public async Task PublishAsync(NotificationKind kind, string title, string message = "", bool highlight = true)
    {
        var cleanTitle = Shorten(title, TitleMaxLength);

        if (cleanTitle.Length == 0)
        {
            return;
        }

        try
        {
            var notification = new Notification
            {
                Kind = kind,
                Title = cleanTitle,
                Message = Shorten(message, MessageMaxLength),
                CreatedAt = timeProvider.GetLocalNow().DateTime
            };

            await repository.AddAsync(notification, Capacity);
            Published?.Invoke(notification, highlight);
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
        }
    }

    public Task<IReadOnlyList<Notification>> ListAsync() => repository.ListAsync(Capacity);

    public Task MarkReadAsync(int id) => repository.MarkReadAsync(id);

    public Task MarkAllReadAsync() => repository.MarkAllReadAsync();

    public Task ClearAsync() => repository.ClearAsync();

    private static string Shorten(string? text, int maxLength)
    {
        var clean = (text ?? string.Empty).Trim();

        return clean.Length <= maxLength ? clean : string.Concat(clean.AsSpan(0, maxLength - 1).TrimEnd(), "…");
    }
}
