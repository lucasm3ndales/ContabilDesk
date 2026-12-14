using CommunityToolkit.Mvvm.ComponentModel;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class AccountFormViewModel : SettingsFormViewModel
{
    private readonly int _id;
    private readonly string _initialCode;
    private readonly string _initialName;

    public AccountFormViewModel(LedgerAccount? account = null, bool isCodeLocked = false)
    {
        IsCodeLocked = isCodeLocked;
        _id = account?.Id ?? 0;
        _code = account?.Code ?? string.Empty;
        _name = account?.Name ?? string.Empty;
        _initialCode = _code;
        _initialName = _name;
    }

    public bool IsNew => _id == 0;

    public bool IsCodeLocked { get; }

    public override string Title => IsNew ? "Nova conta" : "Editar conta";

    public override bool IsDirty => Code.Trim() != _initialCode || Name.Trim() != _initialName;

    public override string SavedTitle => IsNew ? "Conta cadastrada" : "Conta atualizada";

    public override string SavedMessage => $"{Code.Trim()} · {Name.Trim()}";

    [ObservableProperty]
    private string _code;

    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private string? _codeError;

    [ObservableProperty]
    private string? _nameError;

    public override Task<SaveResult> SaveAsync(LedgerService ledger)
    {
        CodeError = null;
        NameError = null;

        return ledger.SaveAccountAsync(new LedgerAccount { Id = _id, Code = Code, Name = Name });
    }

    public override void ApplyErrors(IEnumerable<ValidationError> errors)
    {
        foreach (var error in errors)
        {
            switch (error.Field)
            {
                case nameof(LedgerAccount.Code):
                    CodeError = error.Message;
                    break;
                case nameof(LedgerAccount.Name):
                    NameError = error.Message;
                    break;
            }
        }
    }

    partial void OnCodeChanged(string value) => CodeError = null;

    partial void OnNameChanged(string value) => NameError = null;
}
