using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Payroll;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Selection;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class PayrollViewModel(
    WorkSelection selection,
    PeriodService periods,
    PayrollService payroll,
    IFilePickerService filePicker,
    IDialogService dialogs,
    NotificationService notifications) : PageViewModel
{
    private TableViewModel<PayrollRowViewModel>? _table;
    private Period? _period;
    private int _listedCount;
    private bool _hasSpreadsheet;
    private int _refreshVersion;
    private bool _isLoaded;
    private bool _isSubscribed;

    public override string Title => "Folha";

    public override bool RequiresSelection => true;

    public TableViewModel<PayrollRowViewModel> Table => _table ??= CreateTable();

    public ObservableCollection<PayrollRowViewModel> Rows => Table.Rows;

    public bool HasCompany => selection.Company is not null;

    public bool HasNoCompany => !HasCompany;

    public bool HasRows => Rows.Count > 0;

    public bool CanRecalculate => HasCompany && _hasSpreadsheet && !IsRunning;

    public bool ShowEmptyNotice => _isLoaded && HasCompany && !_hasSpreadsheet;

    public bool ShowFailedNotice => _isLoaded && HasCompany && _hasSpreadsheet && _listedCount == 0;

    public bool ShowNoResultsNotice => _isLoaded && HasCompany && _listedCount > 0 && Table.TotalCount == 0;

    public bool ShowOutsideValidityNotice { get; private set; }

    public string Subtitle => selection.Company is null
        ? string.Empty
        : $"{selection.Company.LegalName.Trim()} · {selection.Period.Month:00}/{selection.Period.Year}";

    public string Summary { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRecalculate))]
    private bool _isRunning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListing))]
    [NotifyPropertyChangedFor(nameof(IsShowingDetail))]
    private PayrollDetailViewModel? _detail;

    public bool IsListing => Detail is null;

    public bool IsShowingDetail => Detail is not null;

    public override Task ActivateAsync()
    {
        Detail = null;

        if (!_isSubscribed)
        {
            selection.Changed += OnSelectionChanged;
            _isSubscribed = true;
        }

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
        IReadOnlyList<PayrollRecord> listed = [];
        Period? period = null;
        var hasSpreadsheet = false;

        if (company is not null)
        {
            try
            {
                period = await periods.EnsureAsync(company.Id, selection.Period);
                listed = await payroll.ListAsync(period.Id);
                hasSpreadsheet = await payroll.HasSpreadsheetAsync(period.Id);
            }
            catch (Exception exception)
            {
                if (version == _refreshVersion)
                {
                    await FailAsync(exception, "Não foi possível carregar a folha.");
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
        _listedCount = listed.Count;
        _hasSpreadsheet = hasSpreadsheet;
        ShowOutsideValidityNotice = listed.Any(record => record.IsOutsideValidity);
        Summary = listed.Count == 0
            ? string.Empty
            : $"{listed.Count} funcionário(s) · Bruto {Total(listed, record => record.GrossPay)} · INSS {Total(listed, record => record.Inss)} · IRRF {Total(listed, record => record.Irrf)} · Líquido {Total(listed, record => record.NetPay)} · FGTS {Total(listed, record => record.Fgts)}";
        Table.Load(listed.Select(record => new PayrollRowViewModel(record, Open)));

        OnPropertyChanged(nameof(HasCompany));
        OnPropertyChanged(nameof(HasNoCompany));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(CanRecalculate));
        OnPropertyChanged(nameof(ShowEmptyNotice));
        OnPropertyChanged(nameof(ShowFailedNotice));
        OnPropertyChanged(nameof(ShowNoResultsNotice));
        OnPropertyChanged(nameof(ShowOutsideValidityNotice));
    }

    [RelayCommand]
    private async Task RecalculateAsync()
    {
        var company = selection.Company;

        if (company is null || _period is null || IsRunning)
        {
            return;
        }

        IsRunning = true;
        PayrollSummary summary;

        try
        {
            summary = await payroll.RecalculateAsync(company, _period);
        }
        catch (PayrollTablesException exception)
        {
            await dialogs.ShowErrorAsync("Revise as tabelas da folha", exception.Message);
            return;
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível recalcular a folha.");
            return;
        }
        finally
        {
            IsRunning = false;
        }

        await notifications.PublishAsync(
            summary.Failed == 0 ? NotificationKind.Success : NotificationKind.Warning,
            "Folha recalculada",
            summary.Failed == 0
                ? $"{summary.Employees} funcionário(s) em {summary.Spreadsheets} planilha(s)."
                : $"{summary.Failed} planilha(s) com erro. Veja a coluna Validação na tela Competência.");
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task SaveTemplateAsync()
    {
        try
        {
            var path = await filePicker.SaveSpreadsheetAsync("Salvar a planilha modelo", $"lancamentos_folha_{selection.Period}.xlsx");

            if (path is null)
            {
                return;
            }

            using var content = new MemoryStream();
            PayrollTemplate.Write(content);
            await File.WriteAllBytesAsync(path, content.ToArray());
            await notifications.PublishAsync(NotificationKind.Success, "Planilha modelo salva", $"{Path.GetFileName(path)}. Preencha e envie na tela Competência.");
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível salvar a planilha modelo.");
        }
    }

    private static string Total(IReadOnlyList<PayrollRecord> records, Func<PayrollRecord, decimal> value) => MoneyText.Format(records.Sum(value));

    private void Open(PayrollRowViewModel row) => Detail = new PayrollDetailViewModel(row.Record, Subtitle, () => Detail = null);

    private Task FailAsync(Exception exception, string message)
    {
        Trace.TraceError(exception.ToString());
        return dialogs.ShowErrorAsync("Algo deu errado", $"{message} Tente novamente; se o problema continuar, feche e abra o aplicativo.");
    }

    private void OnSelectionChanged()
    {
        Detail = null;
        Table.ResetPage();
        _ = RefreshAsync();
    }

    private TableViewModel<PayrollRowViewModel> CreateTable()
    {
        var table = new TableViewModel<PayrollRowViewModel>(
            new Dictionary<string, Func<PayrollRowViewModel, object>>
            {
                [nameof(PayrollRowViewModel.EmployeeName)] = row => row.EmployeeName,
                ["Record.GrossPay"] = row => row.Record.GrossPay,
                ["Record.Inss"] = row => row.Record.Inss,
                ["Record.Irrf"] = row => row.Record.Irrf,
                ["Record.TransportVoucher"] = row => row.Record.TransportVoucher,
                ["Record.NetPay"] = row => row.Record.NetPay,
                ["Record.Fgts"] = row => row.Record.Fgts
            },
            row => [row.EmployeeName, row.GrossText, row.NetText, MoneyText.Plain(row.Record.GrossPay), MoneyText.Plain(row.Record.NetPay)]);
        table.Filtered += () =>
        {
            OnPropertyChanged(nameof(HasRows));
            OnPropertyChanged(nameof(ShowNoResultsNotice));
        };
        return table;
    }
}
