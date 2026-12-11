using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;
using ContabilDesk.UI.Controls;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class NotificationItemViewModel(Notification notification, string timeText, Func<NotificationItemViewModel, Task> markRead) : ObservableObject
{
    public int Id { get; } = notification.Id;

    public NoticeKind Kind { get; } = notification.Kind switch
    {
        NotificationKind.Success => NoticeKind.Success,
        NotificationKind.Warning => NoticeKind.Warning,
        NotificationKind.Error => NoticeKind.Error,
        _ => NoticeKind.Info
    };

    public string Title { get; } = notification.Title;

    public string Message { get; } = notification.Message;

    public bool HasMessage => Message.Length > 0;

    public string TimeText { get; } = timeText;

    public bool IsUnread => !IsRead;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsUnread))]
    private bool _isRead = notification.IsRead;

    [RelayCommand]
    private Task MarkRead() => IsRead ? Task.CompletedTask : markRead(this);
}
