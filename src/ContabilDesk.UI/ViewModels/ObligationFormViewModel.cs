using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Obligations;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class ObligationFormViewModel : ObservableObject, IEditForm
{
    private readonly ObligationDelivery _delivery;
    private readonly DateTime _today;

    public ObligationFormViewModel(
        ObligationDelivery delivery,
        string context,
        DateTime today,
        IAsyncRelayCommand attachReceiptCommand,
        IAsyncRelayCommand openReceiptCommand)
    {
        AttachReceiptCommand = attachReceiptCommand;
        OpenReceiptCommand = openReceiptCommand;
        _delivery = delivery;
        _today = today;
        Context = context;
        _selectedStatus = ObligationStatusOption.Find(delivery.Status);
        _deliveredAt = delivery.DeliveredAt;
        _note = delivery.Note;
    }

    public IAsyncRelayCommand AttachReceiptCommand { get; }

    public IAsyncRelayCommand OpenReceiptCommand { get; }

    public string Code => _delivery.Code;

    public string Title => _delivery.Name;

    public string Context { get; }

    public IReadOnlyList<ObligationStatusOption> StatusChoices => ObligationStatusOption.Choices;

    public bool IsDelivered => SelectedStatus.Value == ObligationStatus.Delivered;

    public string ReceiptText => ReceiptSource is not null
        ? Path.GetFileName(ReceiptSource)
        : RemovesReceipt || _delivery.ReceiptName.Length == 0 ? "Nenhum recibo anexado" : _delivery.ReceiptName;

    public bool CanRemoveReceipt => ReceiptSource is not null || (!RemovesReceipt && _delivery.ReceiptName.Length > 0);

    public bool CanOpenReceipt => ReceiptSource is null && !RemovesReceipt && _delivery.ReceiptPath.Length > 0;

    public ObligationDelivery Delivery => _delivery;

    public bool IsDirty => SelectedStatus.Value != _delivery.Status
        || (IsDelivered && DeliveredAt?.Date != _delivery.DeliveredAt?.Date)
        || Note.Trim() != _delivery.Note
        || ReceiptSource is not null
        || RemovesReceipt;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDelivered))]
    private ObligationStatusOption _selectedStatus;

    [ObservableProperty]
    private DateTime? _deliveredAt;

    [ObservableProperty]
    private string _note;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReceiptText))]
    [NotifyPropertyChangedFor(nameof(CanRemoveReceipt))]
    [NotifyPropertyChangedFor(nameof(CanOpenReceipt))]
    private string? _receiptSource;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReceiptText))]
    [NotifyPropertyChangedFor(nameof(CanRemoveReceipt))]
    [NotifyPropertyChangedFor(nameof(CanOpenReceipt))]
    private bool _removesReceipt;

    [ObservableProperty]
    private string? _deliveredAtError;

    [ObservableProperty]
    private string? _noteError;

    [ObservableProperty]
    private string? _receiptError;

    public void Attach(string path)
    {
        ReceiptSource = path;
        RemovesReceipt = false;
        ReceiptError = null;
    }

    [RelayCommand]
    public void RemoveReceipt()
    {
        ReceiptSource = null;
        RemovesReceipt = _delivery.ReceiptName.Length > 0;
        ReceiptError = null;
    }

    public ObligationChange Build() => new(SelectedStatus.Value!.Value, IsDelivered ? DeliveredAt : null, Note, ReceiptSource, RemovesReceipt);

    partial void OnSelectedStatusChanged(ObligationStatusOption value)
    {
        DeliveredAtError = null;

        if (IsDelivered && DeliveredAt is null)
        {
            DeliveredAt = _today;
        }
    }

    partial void OnDeliveredAtChanged(DateTime? value) => DeliveredAtError = null;

    partial void OnNoteChanged(string value) => NoteError = null;
}
