using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Validation;
using ContabilDesk.Core.Registry;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class CompaniesViewModel(CompanyService service, ICnpjLookup lookup, IDialogService dialogs, NotificationService notifications) : PageViewModel
{
    public override string Title => "Empresas";

    public ObservableCollection<CompanyRowViewModel> Rows { get; } = [];

    public IReadOnlyList<RegimeOption> RegimeFilters => RegimeOption.Filter;

    public bool IsListing => Form is null;

    public bool IsEditing => Form is not null;

    public bool HasRows => Rows.Count > 0;

    public bool IsEmpty => Rows.Count == 0;

    public bool HasFilter => !string.IsNullOrWhiteSpace(SearchText) || SelectedRegimeFilter.Value is not null || ShowInactive;

    public bool ShowNoCompaniesNotice => _isLoaded && IsEmpty && !HasFilter;

    public bool ShowNoResultsNotice => _isLoaded && IsEmpty && HasFilter;

    private int _refreshVersion;
    private bool _isLoaded;
    private bool _isAsking;

    [ObservableProperty]
    private string _searchText = string.Empty;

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

    public override Task ActivateAsync()
    {
        Form = null;
        return RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        var version = ++_refreshVersion;
        var filter = new CompanyFilter(SearchText, SelectedRegimeFilter.Value, ShowInactive);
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
        Rows.Clear();

        foreach (var company in companies)
        {
            Rows.Add(new CompanyRowViewModel(company, Edit, ToggleActiveAsync));
        }

        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasFilter));
        OnPropertyChanged(nameof(ShowNoCompaniesNotice));
        OnPropertyChanged(nameof(ShowNoResultsNotice));
    }

    [RelayCommand]
    private void NewCompany() => Form = new CompanyFormViewModel(lookup, notifications);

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

    private static string Describe(string legalName, string cnpj) => $"{legalName.Trim()} · {Cnpj.Format(cnpj)}";

    private void Edit(CompanyRowViewModel row) => Form = CompanyFormViewModel.Edit(row.Company, lookup, notifications);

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

    partial void OnSearchTextChanged(string value) => _ = RefreshAsync();

    partial void OnSelectedRegimeFilterChanged(RegimeOption value) => _ = RefreshAsync();

    partial void OnShowInactiveChanged(bool value) => _ = RefreshAsync();
}
