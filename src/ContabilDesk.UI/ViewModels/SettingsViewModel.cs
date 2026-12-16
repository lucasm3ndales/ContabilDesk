using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Settings;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class SettingsViewModel(
    LedgerService ledger,
    ISettingStore settings,
    AppFolders folders,
    IFilePickerService filePicker,
    IDialogService dialogs,
    NotificationService notifications,
    PayrollTablesViewModel payrollTables) : PageViewModel
{
    private const string Disabled = "false";

    private TableViewModel<AccountRowViewModel>? _accountTable;
    private TableViewModel<RuleRowViewModel>? _ruleTable;
    private int _accountsVersion;
    private int _rulesVersion;
    private bool _areAccountsLoaded;
    private bool _areRulesLoaded;
    private bool _isLoadingSettings;
    private bool _isAsking;
    private PostingAccounts _loadedPosting = PostingAccounts.Empty;

    public override string Title => "Configurações";

    public string DataFolder => folders.DataFolder;

    public PayrollTablesViewModel PayrollTables => payrollTables;

    public TableViewModel<AccountRowViewModel> AccountTable => _accountTable ??= CreateAccountTable();

    public TableViewModel<RuleRowViewModel> RuleTable => _ruleTable ??= CreateRuleTable();

    public ObservableCollection<AccountRowViewModel> Accounts => AccountTable.Rows;

    public ObservableCollection<RuleRowViewModel> Rules => RuleTable.Rows;

    public bool IsListing => Form is null;

    public bool IsEditing => Form is not null;

    public bool HasAccounts => Accounts.Count > 0;

    public bool ShowNoAccountsNotice => _areAccountsLoaded && !HasAccounts && !HasAccountFilter;

    public bool ShowNoAccountResultsNotice => _areAccountsLoaded && !HasAccounts && HasAccountFilter;

    public bool HasRules => Rules.Count > 0;

    public bool ShowNoRulesNotice => _areRulesLoaded && !HasRules && !HasRuleFilter;

    public bool ShowNoRuleResultsNotice => _areRulesLoaded && !HasRules && HasRuleFilter;

    public bool HasCustomOutputFolder => OutputFolder != folders.DefaultOutputFolder;

    public bool HasPostingChanges => SelectedPosting() != _loadedPosting;

    private bool HasAccountFilter => AccountTable.HasSearch || ShowInactiveAccounts;

    private bool HasRuleFilter => RuleTable.HasSearch || ShowInactiveRules;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListing))]
    [NotifyPropertyChangedFor(nameof(IsEditing))]
    private SettingsFormViewModel? _form;

    [ObservableProperty]
    private bool _isCnpjLookupEnabled = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCustomOutputFolder))]
    private string _outputFolder = folders.DefaultOutputFolder;

    [ObservableProperty]
    private bool _showInactiveAccounts;

    [ObservableProperty]
    private bool _showInactiveRules;

    [ObservableProperty]
    private IReadOnlyList<AccountOption> _accountOptions = [];

    [ObservableProperty]
    private AccountOption? _selectedBank;

    [ObservableProperty]
    private AccountOption? _selectedCustomers;

    [ObservableProperty]
    private AccountOption? _selectedSuppliers;

    [ObservableProperty]
    private string? _bankError;

    [ObservableProperty]
    private string? _customersError;

    [ObservableProperty]
    private string? _suppliersError;

    public override async Task ActivateAsync()
    {
        Form = null;

        try
        {
            await LoadGeneralAsync();

            try
            {
                await ledger.SeedAsync();
            }
            catch (AccountingTablesException exception)
            {
                await dialogs.ShowErrorAsync("Parâmetros iniciais inválidos", exception.Message);
            }

            await LoadPostingAsync(keepChanges: false);
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível carregar as configurações.");
            return;
        }

        await RefreshAccountsAsync();
        await RefreshRulesAsync();
        await payrollTables.RefreshAsync();
    }

    public override async Task<bool> ConfirmLeaveAsync()
    {
        if (Form?.IsDirty != true && !HasPostingChanges)
        {
            return true;
        }

        var discard = await ConfirmDiscardAsync();

        if (discard)
        {
            Form = null;
            _loadedPosting = SelectedPosting();
        }

        return discard;
    }

    public async Task RefreshAccountsAsync()
    {
        var version = ++_accountsVersion;
        IReadOnlyList<LedgerAccount> accounts;

        try
        {
            accounts = await ledger.ListAccountsAsync(new LedgerFilter(AccountTable.SearchText, ShowInactiveAccounts));
        }
        catch (Exception exception)
        {
            if (version == _accountsVersion)
            {
                await FailAsync(exception, "Não foi possível carregar o plano de contas.");
            }

            return;
        }

        if (version != _accountsVersion)
        {
            return;
        }

        _areAccountsLoaded = true;
        AccountTable.Load(accounts.Select(account => new AccountRowViewModel(account, EditAccount, ToggleAccountAsync)));

        OnPropertyChanged(nameof(HasAccounts));
        OnPropertyChanged(nameof(ShowNoAccountsNotice));
        OnPropertyChanged(nameof(ShowNoAccountResultsNotice));
    }

    public async Task RefreshRulesAsync()
    {
        var version = ++_rulesVersion;
        IReadOnlyList<KeywordRule> rules;
        Dictionary<string, string> names;

        try
        {
            rules = await ledger.ListRulesAsync(new LedgerFilter(RuleTable.SearchText, ShowInactiveRules));
            var active = await ledger.ListAccountsAsync(new LedgerFilter());
            var inactive = await ledger.ListAccountsAsync(new LedgerFilter(InactiveOnly: true));
            names = active.Concat(inactive).ToDictionary(account => account.Code, account => account.Name);
        }
        catch (Exception exception)
        {
            if (version == _rulesVersion)
            {
                await FailAsync(exception, "Não foi possível carregar as regras.");
            }

            return;
        }

        if (version != _rulesVersion)
        {
            return;
        }

        _areRulesLoaded = true;
        RuleTable.Load(rules.Select(rule => new RuleRowViewModel(
            rule,
            names.TryGetValue(rule.AccountCode, out var name) ? $"{rule.AccountCode} · {name}" : rule.AccountCode,
            EditRule,
            ToggleRuleAsync)));

        OnPropertyChanged(nameof(HasRules));
        OnPropertyChanged(nameof(ShowNoRulesNotice));
        OnPropertyChanged(nameof(ShowNoRuleResultsNotice));
    }

    [RelayCommand]
    private void NewAccount() => Form = new AccountFormViewModel();

    [RelayCommand]
    private void NewRule() => Form = new RuleFormViewModel(AccountOptions);

    [RelayCommand]
    private async Task Back()
    {
        if (Form is null || (Form.IsDirty && !await ConfirmDiscardAsync()))
        {
            return;
        }

        Form = null;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (Form is not { } form)
        {
            return;
        }

        var (title, message) = (form.SavedTitle, form.SavedMessage);

        try
        {
            var result = await form.SaveAsync(ledger);

            if (!result.IsSuccess)
            {
                form.ApplyErrors(result.Errors);
                return;
            }
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível salvar.");
            return;
        }

        Form = null;
        await notifications.PublishAsync(NotificationKind.Success, title, message);
        await ReloadAsync();
    }

    [RelayCommand]
    private async Task SavePostingAsync()
    {
        var posting = SelectedPosting();
        BankError = null;
        CustomersError = null;
        SuppliersError = null;

        try
        {
            var result = await ledger.SavePostingAccountsAsync(posting);

            if (!result.IsSuccess)
            {
                BankError = result.Errors.FirstOrDefault(error => error.Field == nameof(PostingAccounts.Bank))?.Message;
                CustomersError = result.Errors.FirstOrDefault(error => error.Field == nameof(PostingAccounts.Customers))?.Message;
                SuppliersError = result.Errors.FirstOrDefault(error => error.Field == nameof(PostingAccounts.Suppliers))?.Message;
                return;
            }
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível salvar as contas dos lançamentos.");
            return;
        }

        _loadedPosting = posting;
        await notifications.PublishAsync(NotificationKind.Success, "Contas dos lançamentos atualizadas", "Use Conciliar de novo para aplicar aos lançamentos ainda não confirmados.");
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        ImportSummary summary;

        try
        {
            var paths = await filePicker.PickParametersAsync("Escolher arquivos de parâmetros");

            if (paths.Count == 0 || !await dialogs.ConfirmAsync(
                "Importar parâmetros?",
                "Contas com o mesmo código e regras com a mesma palavra-chave serão atualizadas e reativadas. Nada é apagado.",
                "Importar",
                "Cancelar"))
            {
                return;
            }

            summary = await ledger.ImportAsync(paths);
        }
        catch (AccountingTablesException exception)
        {
            await dialogs.ShowErrorAsync("Arquivo de parâmetros inválido", exception.Message);
            return;
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível importar os parâmetros.");
            return;
        }

        await notifications.PublishAsync(
            NotificationKind.Success,
            "Parâmetros importados",
            $"{summary.AccountsAdded} conta(s) nova(s), {summary.AccountsUpdated} atualizada(s); {summary.RulesAdded} regra(s) nova(s), {summary.RulesUpdated} atualizada(s).");
        await ReloadAsync();
    }

    [RelayCommand]
    private async Task ChooseOutputFolderAsync()
    {
        try
        {
            var folder = await filePicker.PickFolderAsync("Escolher a pasta de saídas");

            if (folder is null)
            {
                return;
            }

            await settings.SetAsync(SettingKeys.OutputFolder, folder);
            OutputFolder = folder;
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível alterar a pasta de saídas.");
        }
    }

    [RelayCommand]
    private async Task RestoreOutputFolderAsync()
    {
        try
        {
            await settings.RemoveAsync(SettingKeys.OutputFolder);
            OutputFolder = folders.DefaultOutputFolder;
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível restaurar a pasta de saídas.");
        }
    }

    private async Task LoadGeneralAsync()
    {
        var lookup = await settings.GetAsync(SettingKeys.CnpjLookup);
        var output = await settings.GetAsync(SettingKeys.OutputFolder);
        _isLoadingSettings = true;

        try
        {
            IsCnpjLookupEnabled = lookup != Disabled;
            OutputFolder = output ?? folders.DefaultOutputFolder;
        }
        finally
        {
            _isLoadingSettings = false;
        }
    }

    private async Task LoadPostingAsync(bool keepChanges)
    {
        var accounts = await ledger.ListAccountsAsync(new LedgerFilter());
        var stored = await ledger.GetPostingAccountsAsync();
        var posting = keepChanges && HasPostingChanges ? SelectedPosting() : stored;

        SelectedBank = null;
        SelectedCustomers = null;
        SelectedSuppliers = null;
        AccountOptions = accounts.Select(account => new AccountOption(account.Code, $"{account.Code} · {account.Name}")).ToList();
        SelectedBank = FindOption(stored.Bank);
        SelectedCustomers = FindOption(stored.Customers);
        SelectedSuppliers = FindOption(stored.Suppliers);
        _loadedPosting = SelectedPosting();
        SelectedBank = FindOption(posting.Bank);
        SelectedCustomers = FindOption(posting.Customers);
        SelectedSuppliers = FindOption(posting.Suppliers);
    }

    private AccountOption? FindOption(string code) => AccountOptions.FirstOrDefault(option => option.Code == code);

    private PostingAccounts SelectedPosting() =>
        new(SelectedBank?.Code ?? string.Empty, SelectedCustomers?.Code ?? string.Empty, SelectedSuppliers?.Code ?? string.Empty);

    private async Task ReloadAsync()
    {
        try
        {
            await LoadPostingAsync(keepChanges: true);
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível carregar as configurações.");
            return;
        }

        await RefreshAccountsAsync();
        await RefreshRulesAsync();
    }

    private async Task EditAccount(AccountRowViewModel row)
    {
        bool isUsed;

        try
        {
            isUsed = await ledger.IsAccountUsedAsync(row.Account.Code);
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível abrir a conta.");
            return;
        }

        Form = new AccountFormViewModel(row.Account, isUsed);
    }

    private void EditRule(RuleRowViewModel row) => Form = new RuleFormViewModel(AccountOptions, row.Rule);

    private async Task ToggleAccountAsync(AccountRowViewModel row)
    {
        var activate = !row.IsActive;

        try
        {
            var result = await ledger.SetAccountActiveAsync(row.Account.Id, activate);

            if (!result.IsSuccess)
            {
                await notifications.PublishAsync(NotificationKind.Warning, activate ? "Conta não reativada" : "Conta não inativada", result.Errors[0].Message);
                return;
            }
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível alterar a situação da conta.");
            return;
        }

        await notifications.PublishAsync(NotificationKind.Success, activate ? "Conta reativada" : "Conta inativada", $"{row.Code} · {row.Name}");
        await ReloadAsync();
    }

    private async Task ToggleRuleAsync(RuleRowViewModel row)
    {
        var activate = !row.IsActive;

        try
        {
            var result = await ledger.SetRuleActiveAsync(row.Rule.Id, activate);

            if (!result.IsSuccess)
            {
                await notifications.PublishAsync(NotificationKind.Warning, activate ? "Regra não reativada" : "Regra não inativada", result.Errors[0].Message);
                return;
            }
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível alterar a situação da regra.");
            return;
        }

        await notifications.PublishAsync(NotificationKind.Success, activate ? "Regra reativada" : "Regra inativada", $"{row.Keyword} · {row.AccountText}");
        await RefreshRulesAsync();
    }

    private async Task<bool> ConfirmDiscardAsync()
    {
        if (_isAsking)
        {
            return false;
        }

        _isAsking = true;

        try
        {
            return await dialogs.ConfirmAsync(
                "Descartar as alterações?",
                "Há alterações nas configurações que ainda não foram salvas. Se continuar, elas serão perdidas.",
                "Descartar",
                "Continuar editando");
        }
        finally
        {
            _isAsking = false;
        }
    }

    private async Task SaveLookupAsync(bool isEnabled)
    {
        try
        {
            await settings.SetAsync(SettingKeys.CnpjLookup, isEnabled ? "true" : Disabled);
        }
        catch (Exception exception)
        {
            _isLoadingSettings = true;
            IsCnpjLookupEnabled = !isEnabled;
            _isLoadingSettings = false;
            await FailAsync(exception, "Não foi possível salvar a opção de busca por CNPJ.");
        }
    }

    private Task FailAsync(Exception exception, string message)
    {
        Trace.TraceError(exception.ToString());
        return dialogs.ShowErrorAsync("Algo deu errado", $"{message} Tente novamente; se o problema continuar, feche e abra o aplicativo.");
    }

    partial void OnIsCnpjLookupEnabledChanged(bool value)
    {
        if (!_isLoadingSettings)
        {
            _ = SaveLookupAsync(value);
        }
    }

    private TableViewModel<AccountRowViewModel> CreateAccountTable()
    {
        var table = new TableViewModel<AccountRowViewModel>(new Dictionary<string, Func<AccountRowViewModel, object>>
        {
            [nameof(AccountRowViewModel.Code)] = row => row.Code,
            [nameof(AccountRowViewModel.Name)] = row => row.Name
        });
        table.Add(new ExtraFilter(() => ShowInactiveAccounts, () => ShowInactiveAccounts = false));
        table.Filtered += () => _ = RefreshAccountsAsync();
        return table;
    }

    private TableViewModel<RuleRowViewModel> CreateRuleTable()
    {
        var table = new TableViewModel<RuleRowViewModel>(new Dictionary<string, Func<RuleRowViewModel, object>>
        {
            [nameof(RuleRowViewModel.Keyword)] = row => row.Keyword,
            [nameof(RuleRowViewModel.DirectionText)] = row => row.DirectionText,
            [nameof(RuleRowViewModel.AccountText)] = row => row.AccountText
        });
        table.Add(new ExtraFilter(() => ShowInactiveRules, () => ShowInactiveRules = false));
        table.Filtered += () => _ = RefreshRulesAsync();
        return table;
    }

    partial void OnShowInactiveAccountsChanged(bool value)
    {
        AccountTable.ResetPage();
        AccountTable.NotifyFilters();
        _ = RefreshAccountsAsync();
    }

    partial void OnShowInactiveRulesChanged(bool value)
    {
        RuleTable.ResetPage();
        RuleTable.NotifyFilters();
        _ = RefreshRulesAsync();
    }

    partial void OnSelectedBankChanged(AccountOption? value) => BankError = null;

    partial void OnSelectedCustomersChanged(AccountOption? value) => CustomersError = null;

    partial void OnSelectedSuppliersChanged(AccountOption? value) => SuppliersError = null;
}
