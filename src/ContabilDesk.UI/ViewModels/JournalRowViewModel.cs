using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class JournalRowViewModel(
    JournalEntry entry,
    string debitText,
    string creditText,
    Func<JournalRowViewModel, Task> confirm,
    Func<JournalRowViewModel, Task> unconfirm,
    Func<JournalRowViewModel, Task> edit,
    Func<JournalRowViewModel, Task> restore)
{
    public JournalEntry Entry { get; } = entry;

    public int Id => Entry.Id;

    public string DateText => Entry.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    public string DebitText { get; } = debitText;

    public string CreditText { get; } = creditText;

    public string AmountText => MoneyText.Format(Entry.Amount);

    public string Description => Entry.Description;

    public bool IsReviewed => Entry.IsReviewed;

    public bool IsNotReviewed => !Entry.IsReviewed;

    public bool IsAdjusted => !Entry.IsSuggested && !Entry.IsReviewed;

    public string StatusText => Entry.IsReviewed ? "Confirmado" : Entry.IsSuggested ? "Sugerido" : "Ajustado";

    [RelayCommand]
    private Task Confirm() => confirm(this);

    [RelayCommand]
    private Task Unconfirm() => unconfirm(this);

    [RelayCommand]
    private Task Edit() => edit(this);

    [RelayCommand]
    private Task Restore() => restore(this);
}
