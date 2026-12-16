using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;
using ContabilDesk.UI.Controls;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class ObligationRowViewModel(
    ObligationDelivery delivery,
    Action<ObligationRowViewModel> open,
    Func<ObligationRowViewModel, Task> toggle,
    Func<ObligationRowViewModel, Task> openReceipt)
{
    public ObligationDelivery Delivery { get; } = delivery;

    public string Name => Delivery.Name;

    public string AreaText => AreaOption.Describe(Delivery.Area);

    public string StatusText => ObligationStatusOption.Find(Delivery.Status).Label;

    public NoticeKind StatusKind => Delivery.Status switch
    {
        ObligationStatus.Delivered => NoticeKind.Success,
        ObligationStatus.Pending => NoticeKind.Warning,
        _ => NoticeKind.Info
    };

    public string DeliveredText => Delivery.DeliveredAt?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? string.Empty;

    public string ReceiptName => Delivery.ReceiptName;

    public string Note => Delivery.Note;

    public bool IsDelivered => Delivery.Status == ObligationStatus.Delivered;

    public bool IsNotDelivered => !IsDelivered;

    public bool HasReceipt => Delivery.ReceiptPath.Length > 0;

    [RelayCommand]
    private void Open() => open(this);

    [RelayCommand]
    private Task Toggle() => toggle(this);

    [RelayCommand]
    private Task OpenReceipt() => openReceipt(this);
}
