using CommunityToolkit.Mvvm.ComponentModel;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class JournalFormViewModel : ObservableObject, IEditForm
{
    private readonly JournalEntry _entry;

    public JournalFormViewModel(JournalRowViewModel row, IReadOnlyList<AccountOption> accounts, string context)
    {
        _entry = row.Entry;
        Accounts = accounts;
        Context = context;
        Movement = $"{row.DateText} · {row.AmountText}";
        _selectedDebit = accounts.FirstOrDefault(option => option.Code == _entry.DebitAccount);
        _selectedCredit = accounts.FirstOrDefault(option => option.Code == _entry.CreditAccount);
        _description = _entry.Description;
        _note = _entry.Note;
    }

    public int Id => _entry.Id;

    public IReadOnlyList<AccountOption> Accounts { get; }

    public string Title => "Editar lançamento";

    public string Context { get; }

    public string Movement { get; }

    public bool IsDirty => (SelectedDebit?.Code ?? string.Empty) != _entry.DebitAccount
        || (SelectedCredit?.Code ?? string.Empty) != _entry.CreditAccount
        || Description.Trim() != _entry.Description
        || Note.Trim() != _entry.Note;

    [ObservableProperty]
    private AccountOption? _selectedDebit;

    [ObservableProperty]
    private AccountOption? _selectedCredit;

    [ObservableProperty]
    private string _description;

    [ObservableProperty]
    private string _note;

    [ObservableProperty]
    private string? _debitError;

    [ObservableProperty]
    private string? _creditError;

    [ObservableProperty]
    private string? _descriptionError;

    [ObservableProperty]
    private string? _noteError;

    partial void OnSelectedDebitChanged(AccountOption? value) => DebitError = null;

    partial void OnSelectedCreditChanged(AccountOption? value) => CreditError = null;

    partial void OnDescriptionChanged(string value) => DescriptionError = null;

    partial void OnNoteChanged(string value) => NoteError = null;
}
