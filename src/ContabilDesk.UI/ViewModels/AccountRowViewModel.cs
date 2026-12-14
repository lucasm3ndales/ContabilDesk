using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class AccountRowViewModel(LedgerAccount account, Func<AccountRowViewModel, Task> edit, Func<AccountRowViewModel, Task> toggleActive)
{
    public LedgerAccount Account { get; } = account;

    public string Code => Account.Code;

    public string Name => Account.Name;

    public bool IsActive => Account.IsActive;

    [RelayCommand]
    private Task Edit() => edit(this);

    [RelayCommand]
    private Task ToggleActive() => toggleActive(this);
}
