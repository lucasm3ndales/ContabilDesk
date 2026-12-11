using ContabilDesk.UI.Controls;
using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class NotificationCenterViewModel : ObservableObject
{
    private readonly NotificationService _service;
    private readonly IDialogService _dialogs;
    private readonly TimeProvider _timeProvider;
    private readonly SynchronizationContext? _context = SynchronizationContext.Current;
    private int _refreshVersion;
    private int _toastVersion;

    public NotificationCenterViewModel(NotificationService service, IDialogService dialogs, TimeProvider timeProvider)
    {
        _service = service;
        _dialogs = dialogs;
        _timeProvider = timeProvider;
        _service.Published += OnPublished;
    }

    public ObservableCollection<NotificationItemViewModel> Items { get; } = [];

    public TimeSpan ToastDuration { get; set; } = TimeSpan.FromSeconds(5);

    public bool HasItems => Items.Count > 0;

    public bool IsEmpty => Items.Count == 0;

    public bool HasUnread => UnreadCount > 0;

    public string UnreadText => UnreadCount > 99 ? "99+" : UnreadCount.ToString();

    public string BellTip => UnreadCount switch
    {
        0 => "Notificações",
        1 => "Notificações (1 não lida)",
        _ => $"Notificações ({UnreadCount} não lidas)"
    };

    public string UnreadSummary => UnreadCount == 1 ? "1 não lida" : $"{UnreadCount} não lidas";

    public bool HasToast => Toast is not null;

    public NoticeKind ToastKind => Toast?.Kind ?? NoticeKind.Info;

    public string ToastTitle => Toast?.Title ?? string.Empty;

    public string ToastMessage => Toast?.Message ?? string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnread))]
    [NotifyPropertyChangedFor(nameof(UnreadText))]
    [NotifyPropertyChangedFor(nameof(BellTip))]
    [NotifyPropertyChangedFor(nameof(UnreadSummary))]
    private int _unreadCount;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasToast))]
    [NotifyPropertyChangedFor(nameof(ToastKind))]
    [NotifyPropertyChangedFor(nameof(ToastTitle))]
    [NotifyPropertyChangedFor(nameof(ToastMessage))]
    private NotificationItemViewModel? _toast;

    public async Task InitializeAsync() => await RefreshAsync();

    public async Task RefreshAsync()
    {
        var version = ++_refreshVersion;
        IReadOnlyList<Notification> notifications;

        try
        {
            notifications = await _service.ListAsync();
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
            return;
        }

        if (version != _refreshVersion)
        {
            return;
        }

        Items.Clear();

        foreach (var notification in notifications)
        {
            Items.Add(Create(notification));
        }

        UnreadCount = Items.Count(item => item.IsUnread);
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(IsEmpty));
    }

    [RelayCommand]
    private async Task Toggle()
    {
        IsOpen = !IsOpen;

        if (IsOpen)
        {
            Toast = null;
            await RefreshAsync();
        }
    }

    [RelayCommand]
    private void Close() => IsOpen = false;

    [RelayCommand]
    private void DismissToast()
    {
        _toastVersion++;
        Toast = null;
    }

    [RelayCommand]
    private async Task MarkAllRead()
    {
        try
        {
            await _service.MarkAllReadAsync();
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível marcar as notificações como lidas.");
            return;
        }

        await RefreshAsync();
    }

    [RelayCommand]
    private async Task Clear()
    {
        if (Items.Count == 0)
        {
            return;
        }

        var confirmed = await _dialogs.ConfirmAsync(
            "Limpar as notificações?",
            "Todo o histórico de notificações será apagado. Essa ação não pode ser desfeita.",
            "Limpar",
            "Cancelar");

        if (!confirmed)
        {
            return;
        }

        try
        {
            await _service.ClearAsync();
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível limpar as notificações.");
            return;
        }

        await RefreshAsync();
    }

    private NotificationItemViewModel Create(Notification notification) =>
        new(notification, FormatTime(notification.CreatedAt), MarkReadAsync);

    private async Task MarkReadAsync(NotificationItemViewModel item)
    {
        try
        {
            await _service.MarkReadAsync(item.Id);
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível marcar a notificação como lida.");
            return;
        }

        await RefreshAsync();
    }

    private string FormatTime(DateTime createdAt)
    {
        var today = _timeProvider.GetLocalNow().Date;

        return createdAt.Date == today
            ? $"Hoje, {createdAt:HH:mm}"
            : createdAt.Date == today.AddDays(-1)
                ? $"Ontem, {createdAt:HH:mm}"
                : $"{createdAt:dd/MM/yyyy HH:mm}";
    }

    private void OnPublished(Notification notification, bool highlight) => Post(() =>
    {
        if (highlight && !IsOpen)
        {
            ShowToast(Create(notification));
        }

        _ = RefreshAsync();
    });

    private void ShowToast(NotificationItemViewModel item)
    {
        var version = ++_toastVersion;
        Toast = item;
        _ = HideToastAsync(version);
    }

    private async Task HideToastAsync(int version)
    {
        await Task.Delay(ToastDuration);
        Post(() =>
        {
            if (version == _toastVersion)
            {
                Toast = null;
            }
        });
    }

    private void Post(Action action)
    {
        if (_context is null || SynchronizationContext.Current == _context)
        {
            action();
        }
        else
        {
            _context.Post(_ => action(), null);
        }
    }

    private Task FailAsync(Exception exception, string message)
    {
        Trace.TraceError(exception.ToString());
        return _dialogs.ShowErrorAsync("Algo deu errado", $"{message} Tente novamente; se o problema continuar, feche e abra o aplicativo.");
    }
}
