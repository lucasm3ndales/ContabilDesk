using CommunityToolkit.Mvvm.ComponentModel;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class RuleFormViewModel : SettingsFormViewModel
{
    private readonly int _id;
    private readonly (string Keyword, RuleDirection Direction, string Account) _initialState;

    public RuleFormViewModel(IReadOnlyList<AccountOption> accounts, KeywordRule? rule = null)
    {
        AccountOptions = accounts;
        _id = rule?.Id ?? 0;
        _keyword = rule?.Keyword ?? string.Empty;
        _selectedDirection = RuleDirectionOption.Find(rule?.Direction ?? RuleDirection.Debit);
        _selectedAccount = accounts.FirstOrDefault(option => option.Code == rule?.AccountCode);
        _initialState = CaptureState();
    }

    public IReadOnlyList<AccountOption> AccountOptions { get; }

    public IReadOnlyList<RuleDirectionOption> DirectionOptions => RuleDirectionOption.All;

    public bool IsNew => _id == 0;

    public override string Title => IsNew ? "Nova regra" : "Editar regra";

    public override bool IsDirty => CaptureState() != _initialState;

    public override string SavedTitle => IsNew ? "Regra cadastrada" : "Regra atualizada";

    public override string SavedMessage => $"{Keyword.Trim()} · {SelectedAccount?.Label}";

    [ObservableProperty]
    private string _keyword;

    [ObservableProperty]
    private RuleDirectionOption _selectedDirection;

    [ObservableProperty]
    private AccountOption? _selectedAccount;

    [ObservableProperty]
    private string? _keywordError;

    [ObservableProperty]
    private string? _accountError;

    public override Task<SaveResult> SaveAsync(LedgerService ledger)
    {
        KeywordError = null;
        AccountError = null;

        return ledger.SaveRuleAsync(new KeywordRule
        {
            Id = _id,
            Keyword = Keyword,
            Direction = SelectedDirection.Value,
            AccountCode = SelectedAccount?.Code ?? string.Empty
        });
    }

    public override void ApplyErrors(IEnumerable<ValidationError> errors)
    {
        foreach (var error in errors)
        {
            switch (error.Field)
            {
                case nameof(KeywordRule.Keyword):
                    KeywordError = error.Message;
                    break;
                case nameof(KeywordRule.AccountCode):
                    AccountError = error.Message;
                    break;
            }
        }
    }

    partial void OnKeywordChanged(string value) => KeywordError = null;

    partial void OnSelectedDirectionChanged(RuleDirectionOption value) => KeywordError = null;

    partial void OnSelectedAccountChanged(AccountOption? value) => AccountError = null;

    private (string Keyword, RuleDirection Direction, string Account) CaptureState() =>
        (Keyword.Trim(), SelectedDirection.Value, SelectedAccount?.Code ?? string.Empty);
}
