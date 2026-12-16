using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;
using ContabilDesk.UI.Controls;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class DocumentRowViewModel(Document document, Func<DocumentRowViewModel, Task> trash, Func<DocumentRowViewModel, Task> restore, Func<DocumentRowViewModel, Task> move, Action selectionChanged) : ObservableObject
{
    private const double Kilobyte = 1024;

    public Document Document { get; } = document;

    [ObservableProperty]
    private bool _isSelected;

    public int Id => Document.Id;

    public string Name => Document.OriginalName;

    public string KindText => Describe(Document.Kind);

    public static string Describe(DocumentKind kind) => kind switch
    {
        DocumentKind.NFe => "NF-e",
        DocumentKind.NFCe => "NFC-e",
        DocumentKind.NFSe => "NFS-e",
        DocumentKind.Ofx => "Extrato OFX",
        DocumentKind.Pdf => "PDF",
        DocumentKind.PdfStatement => "Extrato em PDF",
        DocumentKind.PaySlip => "Holerite em PDF",
        DocumentKind.Payroll => "Planilha da folha",
        _ => "Desconhecido"
    };

    public string SizeText => FormatSize(Document.Size);

    public string UploadedText => Document.UploadedAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

    public bool IsTrashed => Document.Status == DocumentStatus.Trashed;

    public bool IsNotTrashed => !IsTrashed;

    public NoticeKind StatusKind => Document.Status switch
    {
        DocumentStatus.Failed => NoticeKind.Error,
        DocumentStatus.Received or DocumentStatus.Validated when NeedsConference => NoticeKind.Warning,
        DocumentStatus.Validated or DocumentStatus.Processed or DocumentStatus.Reviewed => NoticeKind.Success,
        _ => NoticeKind.Info
    };

    public string StatusText => Document.Status switch
    {
        DocumentStatus.Failed => "Erro",
        DocumentStatus.Received or DocumentStatus.Validated when NeedsConference => "Conferir",
        DocumentStatus.Received => "Recebido",
        DocumentStatus.Validated => "Validado",
        DocumentStatus.Processed => "Processado",
        DocumentStatus.Reviewed => "Revisado",
        _ => "Na lixeira"
    };

    public string Message => Document.Message;

    private bool NeedsConference => Document.Kind is DocumentKind.Pdf or DocumentKind.PdfStatement or DocumentKind.PaySlip;

    public static string FormatSize(long bytes)
    {
        var text = bytes switch
        {
            < 1024 => $"{bytes} B",
            < 1024 * 1024 => $"{(bytes / Kilobyte).ToString("0.#", CultureInfo.InvariantCulture)} KB",
            _ => $"{(bytes / Kilobyte / Kilobyte).ToString("0.#", CultureInfo.InvariantCulture)} MB"
        };

        return text.Replace('.', ',');
    }

    partial void OnIsSelectedChanged(bool value) => selectionChanged();

    [RelayCommand]
    private Task Trash() => trash(this);

    [RelayCommand]
    private Task Restore() => restore(this);

    [RelayCommand]
    private Task Move() => move(this);
}
