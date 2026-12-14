using CommunityToolkit.Mvvm.ComponentModel;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class ClassificationFormViewModel : ObservableObject, IEditForm
{
    private readonly string _initialCode;

    public ClassificationFormViewModel(Company company, Period period, StatementRowViewModel row, IReadOnlyList<AccountOption> accounts, string context)
    {
        Company = company;
        Period = period;
        Row = row;
        Accounts = accounts;
        Context = context;
        _selectedAccount = accounts.FirstOrDefault(option => option.Code == row.Entry.AccountCode);
        _initialCode = _selectedAccount?.Code ?? string.Empty;
    }

    public Company Company { get; }

    public Period Period { get; }

    public StatementRowViewModel Row { get; }

    public IReadOnlyList<AccountOption> Accounts { get; }

    public string Context { get; }

    public string Title => "Classificar movimento";

    public string Movement => $"{Row.DateText} · {Row.KindText} · {MoneyText.Format(Row.Entry.Amount)}";

    public string Description => Row.Description;

    public string CurrentText => $"Classificação atual: {Row.CategoryText}";

    public bool IsDirty => (SelectedAccount?.Code ?? string.Empty) != _initialCode;

    [ObservableProperty]
    private AccountOption? _selectedAccount;

    [ObservableProperty]
    private string? _accountError;

    partial void OnSelectedAccountChanged(AccountOption? value) => AccountError = null;
}
