using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Obligations;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Selection;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class ObligationsViewModel(
    WorkSelection selection,
    PeriodService periods,
    ObligationService obligations,
    IFilePickerService filePicker,
    IFileLauncher launcher,
    IDialogService dialogs,
    NotificationService notifications,
    TimeProvider timeProvider) : FormPageViewModel<ObligationFormViewModel>(dialogs)
{
    private TableViewModel<ObligationRowViewModel>? _table;
    private IReadOnlyList<ObligationDelivery> _listed = [];
    private Period? _period;
    private int _refreshVersion;
    private bool _isLoaded;
    private bool _isSubscribed;

    public override string Title => "Obrigações";

    public override bool RequiresSelection => true;

    public TableViewModel<ObligationRowViewModel> Table => _table ??= CreateTable();

    public ObservableCollection<ObligationRowViewModel> Rows => Table.Rows;

    public IReadOnlyList<ObligationStatusOption> StatusFilters => ObligationStatusOption.Filter;

    public bool HasCompany => selection.Company is not null;

    public bool HasNoCompany => !HasCompany;

    public bool HasRows => Rows.Count > 0;

    public bool ShowEmptyNotice => _isLoaded && HasCompany && _listed.Count == 0;

    public bool ShowNoResultsNotice => _isLoaded && HasCompany && _listed.Count > 0 && Table.TotalCount == 0;

    public bool ShowExampleNotice { get; private set; }

    public string Subtitle => selection.Company is null
        ? string.Empty
        : $"{selection.Company.LegalName.Trim()} · {selection.Period.Month:00}/{selection.Period.Year}";

    public string Summary { get; private set; } = string.Empty;

    [ObservableProperty]
    private ObligationStatusOption _selectedStatusFilter = ObligationStatusOption.Any;

    public override Task ActivateAsync()
    {
        if (!_isSubscribed)
        {
            selection.Changed += OnSelectionChanged;
            _isSubscribed = true;
        }

        Form = null;
        return RefreshAsync();
    }

    public override void Deactivate()
    {
        if (_isSubscribed)
        {
            selection.Changed -= OnSelectionChanged;
            _isSubscribed = false;
        }
    }

    public async Task RefreshAsync()
    {
        var version = ++_refreshVersion;
        var company = selection.Company;
        Table.Follow((company?.Id, selection.Period));
        Period? period = null;
        var checklist = new ObligationChecklist([], false);

        if (company is not null)
        {
            try
            {
                period = await periods.EnsureAsync(company.Id, selection.Period);
                checklist = await obligations.ListAsync(company, period);
            }
            catch (ObligationCatalogException exception)
            {
                if (version == _refreshVersion)
                {
                    await Dialogs.ShowErrorAsync("Revise a lista de obrigações", exception.Message);
                }

                return;
            }
            catch (Exception exception)
            {
                if (version == _refreshVersion)
                {
                    await FailAsync(exception, "Não foi possível carregar as obrigações.");
                }

                return;
            }
        }

        if (version != _refreshVersion)
        {
            return;
        }

        _period = period;
        _isLoaded = true;
        _listed = checklist.Items;
        ShowExampleNotice = company is not null && checklist.IsExample;
        var delivered = _listed.Count(item => item.Status == ObligationStatus.Delivered);
        var pending = _listed.Count(item => item.Status == ObligationStatus.Pending);
        Summary = _listed.Count == 0 ? string.Empty : $"{_listed.Count} obrigação(ões) · {delivered} entregue(s) · {pending} pendente(s)";
        Table.Load(_listed
            .Where(item => SelectedStatusFilter.Value is null || item.Status == SelectedStatusFilter.Value)
            .Select(item => new ObligationRowViewModel(item, Open, ToggleAsync, row => OpenReceiptFileAsync(row.Delivery))));

        OnPropertyChanged(nameof(HasCompany));
        OnPropertyChanged(nameof(HasNoCompany));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(ShowEmptyNotice));
        OnPropertyChanged(nameof(ShowNoResultsNotice));
        OnPropertyChanged(nameof(ShowExampleNotice));
    }

    protected override async Task SaveAsync()
    {
        if (Form is not { } form || selection.Company is not { } company || _period is null)
        {
            return;
        }

        try
        {
            var result = await obligations.SaveAsync(company, _period, form.Code, form.Build());

            if (!result.IsSuccess)
            {
                form.DeliveredAtError = result.Errors.FirstOrDefault(error => error.Field == nameof(ObligationDelivery.DeliveredAt))?.Message;
                form.NoteError = result.Errors.FirstOrDefault(error => error.Field == nameof(ObligationDelivery.Note))?.Message;
                form.ReceiptError = result.Errors.FirstOrDefault(error => error.Field == nameof(ObligationDelivery.ReceiptName))?.Message;

                if (form.DeliveredAtError is null && form.NoteError is null && form.ReceiptError is null)
                {
                    await notifications.PublishAsync(NotificationKind.Warning, "Obrigação não salva", result.Errors[0].Message);
                }

                return;
            }
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível salvar a obrigação.");
            return;
        }

        Form = null;
        await notifications.PublishAsync(NotificationKind.Success, "Obrigação atualizada", form.Title);
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task AttachReceiptAsync()
    {
        if (Form is not { } form)
        {
            return;
        }

        try
        {
            if (await filePicker.PickAttachmentAsync("Escolher o recibo ou a guia") is { } path)
            {
                form.Attach(path);
            }
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível abrir a seleção de arquivos.");
        }
    }

    [RelayCommand]
    private Task OpenCurrentReceipt() => Form is { } form ? OpenReceiptFileAsync(form.Delivery) : Task.CompletedTask;

    [RelayCommand]
    private async Task ImportCatalogAsync()
    {
        try
        {
            var path = (await filePicker.PickParametersAsync("Importar a lista de obrigações")).FirstOrDefault();

            if (path is null || !await Dialogs.ConfirmAsync(
                    "Trocar a lista de obrigações?",
                    "A lista do arquivo substitui a atual para todas as empresas. Os registros já salvos são mantidos.",
                    "Importar",
                    "Cancelar"))
            {
                return;
            }

            var catalog = await obligations.ImportCatalogAsync(path);
            await notifications.PublishAsync(NotificationKind.Success, "Lista de obrigações importada", $"{catalog.Definitions.Count} obrigação(ões).");
        }
        catch (ObligationCatalogException exception)
        {
            await Dialogs.ShowErrorAsync("Revise o arquivo", exception.Message);
            return;
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível importar a lista de obrigações.");
            return;
        }

        await RefreshAsync();
    }

    private void Open(ObligationRowViewModel row) => Form = new ObligationFormViewModel(
        row.Delivery.Clone(),
        Subtitle,
        timeProvider.GetLocalNow().Date,
        AttachReceiptCommand,
        OpenCurrentReceiptCommand);

    private async Task ToggleAsync(ObligationRowViewModel row)
    {
        if (selection.Company is not { } company || _period is null)
        {
            return;
        }

        try
        {
            var result = await obligations.ToggleAsync(company, _period, row.Delivery.Code);

            if (!result.IsSuccess)
            {
                await notifications.PublishAsync(NotificationKind.Warning, "Obrigação não salva", result.Errors[0].Message);
            }
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível alterar a obrigação.");
        }

        await RefreshAsync();
    }

    private async Task OpenReceiptFileAsync(ObligationDelivery delivery)
    {
        try
        {
            if (!await launcher.OpenAsync(obligations.LocateReceipt(delivery)))
            {
                await Dialogs.ShowErrorAsync("Algo deu errado", $"Não foi possível abrir o recibo {delivery.ReceiptName}.");
            }
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível abrir o recibo.");
        }
    }

    private void OnSelectionChanged()
    {
        Form = null;
        Table.ResetPage();
        _ = RefreshAsync();
    }

    partial void OnSelectedStatusFilterChanged(ObligationStatusOption value)
    {
        Table.ResetPage();
        Table.NotifyFilters();
        _ = RefreshAsync();
    }

    private TableViewModel<ObligationRowViewModel> CreateTable()
    {
        var table = new TableViewModel<ObligationRowViewModel>(
            new Dictionary<string, Func<ObligationRowViewModel, object>>
            {
                [nameof(ObligationRowViewModel.Name)] = row => row.Name,
                [nameof(ObligationRowViewModel.AreaText)] = row => row.AreaText,
                [nameof(ObligationRowViewModel.StatusText)] = row => row.StatusText,
                ["Delivery.DeliveredAt"] = row => row.Delivery.DeliveredAt ?? DateTime.MinValue,
                [nameof(ObligationRowViewModel.ReceiptName)] = row => row.ReceiptName,
                [nameof(ObligationRowViewModel.Note)] = row => row.Note
            },
            row => [row.Name, row.AreaText, row.StatusText, row.ReceiptName, row.Note]);
        table.Add(new ExtraFilter(() => SelectedStatusFilter != ObligationStatusOption.Any, () => SelectedStatusFilter = ObligationStatusOption.Any));
        table.Filtered += () =>
        {
            OnPropertyChanged(nameof(HasRows));
            OnPropertyChanged(nameof(ShowNoResultsNotice));
        };
        return table;
    }
}
