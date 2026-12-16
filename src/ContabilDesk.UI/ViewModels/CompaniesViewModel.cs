using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Validation;
using ContabilDesk.Core.Registry;
using ContabilDesk.Core.Settings;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class CompaniesViewModel(CompanyService service, ICnpjLookup lookup, ISettingStore settings, IDialogService dialogs, NotificationService notifications, LedgerService ledger) : PageViewModel
{
    private IReadOnlyList<Account> _accounts = [];
    public override string Title => "Empresas";

    public TableViewModel<CompanyRowViewModel> Table => _table ??= CreateTable();

    public ObservableCollection<CompanyRowViewModel> Rows => Table.Rows;

    public IReadOnlyList<RegimeOption> RegimeFilters => RegimeOption.Filter;

    public bool IsListing => Form is null;

    public bool IsEditing => Form is not null;

    public bool HasRows => Rows.Count > 0;

    public bool IsEmpty => Rows.Count == 0;

    public bool HasFilter => Table.HasSearch || SelectedRegimeFilter.Value is not null || ShowInactive;

    public bool ShowNoCompaniesNotice => _isLoaded && IsEmpty && !HasFilter;

    public bool ShowNoResultsNotice => _isLoaded && IsEmpty && HasFilter;

    private TableViewModel<CompanyRowViewModel>? _table;
    private int _refreshVersion;
    private bool _isLoaded;
    private bool _isAsking;
    private bool _isLookupEnabled = true;

    [ObservableProperty]
    private RegimeOption _selectedRegimeFilter = RegimeOption.Any;

    [ObservableProperty]
    private bool _showInactive;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListing))]
    [NotifyPropertyChangedFor(nameof(IsEditing))]
    private CompanyFormViewModel? _form;

    public override async Task<bool> ConfirmLeaveAsync()
    {
        if (Form?.IsDirty != true)
        {
            return true;
        }

        if (_isAsking)
        {
            return false;
        }

        _isAsking = true;

        try
        {
            var discard = await dialogs.ConfirmAsync(
                "Descartar as alterações?",
                "Você alterou dados desta empresa que ainda não foram salvos. Se continuar, essas alterações serão perdidas.",
                "Descartar",
                "Continuar editando");

            if (discard)
            {
                Form = null;
            }

            return discard;
        }
        finally
        {
            _isAsking = false;
        }
    }

    public override async Task ActivateAsync()
    {
        Form = null;

        try
        {
            _isLookupEnabled = await settings.GetAsync(SettingKeys.CnpjLookup) != "false";
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
            _isLookupEnabled = false;
        }

        _accounts = await LoadAccountsAsync();
        await RefreshAsync();
    }

    public Func<Company, Task>? PeriodOpener { get; set; }

    public async Task RefreshAsync()
    {
        var version = ++_refreshVersion;
        var filter = new CompanyFilter(Table.SearchText, SelectedRegimeFilter.Value, ShowInactive);
        IReadOnlyList<Company> companies;

        try
        {
            companies = await service.ListAsync(filter);
        }
        catch (Exception exception)
        {
            if (version == _refreshVersion)
            {
                await FailAsync(exception, "Não foi possível carregar as empresas.");
            }

            return;
        }

        if (version != _refreshVersion)
        {
            return;
        }

        _isLoaded = true;
        Table.Load(companies.Select(company => new CompanyRowViewModel(company, Edit, ToggleActiveAsync, OpenPeriodAsync)));

        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasFilter));
        OnPropertyChanged(nameof(ShowNoCompaniesNotice));
        OnPropertyChanged(nameof(ShowNoResultsNotice));
    }

    [RelayCommand]
    private void NewCompany() => Form = new CompanyFormViewModel(lookup, notifications, _isLookupEnabled, _accounts);

    [RelayCommand]
    private async Task Back()
    {
        if (Form is not null && await ConfirmLeaveAsync())
        {
            Form = null;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (Form is null)
        {
            return;
        }

        var isParsed = Form.TryBuildCompany(out var company);
        var isNew = company.Id == 0;
        IReadOnlyList<ValidationError> errors;

        try
        {
            errors = isParsed
                ? (await service.SaveAsync(company)).Errors
                : await service.ValidateAsync(company);
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível salvar a empresa.");
            return;
        }

        if (!isParsed || errors.Count > 0)
        {
            Form.ApplyErrors(errors);
            return;
        }

        Form = null;
        await notifications.PublishAsync(
            NotificationKind.Success,
            isNew ? "Empresa cadastrada" : "Empresa atualizada",
            Describe(company.LegalName, company.Cnpj));
        await RefreshAsync();
    }

    private async Task OpenPeriodAsync(CompanyRowViewModel row)
    {
        if (PeriodOpener is null)
        {
            return;
        }

        try
        {
            await PeriodOpener(row.Company);
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível abrir a competência.");
        }
    }

    private static string Describe(string legalName, string cnpj) => $"{legalName.Trim()} · {Cnpj.Format(cnpj)}";

    private void Edit(CompanyRowViewModel row) => Form = CompanyFormViewModel.Edit(row.Company, lookup, notifications, _isLookupEnabled, _accounts);

    private async Task<IReadOnlyList<Account>> LoadAccountsAsync()
    {
        try
        {
            await ledger.SeedAsync();
            return (await ledger.ListAccountsAsync(new LedgerFilter()))
                .Select(account => new Account(account.Code, account.Name))
                .ToList();
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
            return [];
        }
    }

    private async Task ToggleActiveAsync(CompanyRowViewModel row)
    {
        try
        {
            await service.SetActiveAsync(row.Id, !row.IsActive);
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível alterar a situação da empresa.");
            return;
        }

        await notifications.PublishAsync(
            NotificationKind.Success,
            row.IsActive ? "Empresa inativada" : "Empresa reativada",
            Describe(row.LegalName, row.Company.Cnpj));
        await RefreshAsync();
    }

    private Task FailAsync(Exception exception, string message)
    {
        Trace.TraceError(exception.ToString());
        return dialogs.ShowErrorAsync("Algo deu errado", $"{message} Tente novamente; se o problema continuar, feche e abra o aplicativo.");
    }

    private TableViewModel<CompanyRowViewModel> CreateTable()
    {
        var table = new TableViewModel<CompanyRowViewModel>(new Dictionary<string, Func<CompanyRowViewModel, object>>
        {
            [nameof(CompanyRowViewModel.LegalName)] = row => row.LegalName,
            [nameof(CompanyRowViewModel.CnpjText)] = row => row.CnpjText,
            [nameof(CompanyRowViewModel.Regime)] = row => row.Regime,
            [nameof(CompanyRowViewModel.Situation)] = row => row.Situation
        });
        table.Add(new ExtraFilter(() => SelectedRegimeFilter != RegimeOption.Any, () => SelectedRegimeFilter = RegimeOption.Any));
        table.Add(new ExtraFilter(() => ShowInactive, () => ShowInactive = false));
        table.Filtered += () => _ = RefreshAsync();
        return table;
    }

    partial void OnSelectedRegimeFilterChanged(RegimeOption value) => ApplyFilter();

    partial void OnShowInactiveChanged(bool value) => ApplyFilter();

    private void ApplyFilter()
    {
        Table.ResetPage();
        Table.NotifyFilters();
        _ = RefreshAsync();
    }
}
