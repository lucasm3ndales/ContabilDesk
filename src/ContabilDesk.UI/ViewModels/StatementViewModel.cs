using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Selection;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class StatementViewModel(
    WorkSelection selection,
    PeriodService periods,
    ReconciliationService reconciliation,
    IDialogService dialogs,
    NotificationService notifications) : PageViewModel
{
    private TableViewModel<StatementRowViewModel>? _table;
    private int _toggledCount;
    private int _refreshVersion;
    private bool _isLoaded;
    private bool _isSubscribed;
    private Period? _period;

    public override string Title => "Extrato bancário";

    public override bool RequiresSelection => true;

    public TableViewModel<StatementRowViewModel> Table => _table ??= CreateTable();

    public ObservableCollection<StatementRowViewModel> Rows => Table.Rows;

    public bool HasCompany => selection.Company is not null;

    public bool HasNoCompany => !HasCompany;

    public bool HasRows => Rows.Count > 0;

    public bool CanReconcile => HasCompany && !IsRunning && _hasEntries;

    public bool ShowEmptyNotice => _isLoaded && HasCompany && !_hasEntries;

    public bool ShowNoResultsNotice => _isLoaded && HasCompany && _hasEntries && _toggledCount == 0;

    public bool ShowNoMatchesNotice => _isLoaded && HasCompany && _toggledCount > 0 && Table.TotalCount == 0;

    public string Subtitle => selection.Company is null
        ? string.Empty
        : $"{selection.Company.LegalName.Trim()} · {selection.Period.Month:00}/{selection.Period.Year}";

    public string Summary { get; private set; } = string.Empty;

    private bool _hasEntries;

    [ObservableProperty]
    private bool _onlyUnclassified;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanReconcile))]
    private bool _isRunning;

    public override Task ActivateAsync()
    {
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
        IReadOnlyList<StatementEntry> listed = [];
        Period? period = null;

        if (company is not null)
        {
            try
            {
                period = await periods.EnsureAsync(company.Id, selection.Period);
                listed = await reconciliation.ListStatementAsync(period.Id);
            }
            catch (Exception exception)
            {
                if (version == _refreshVersion)
                {
                    await FailAsync(exception, "Não foi possível carregar o extrato.");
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
        _hasEntries = listed.Count > 0;
        var toggled = listed.Where(entry => !OnlyUnclassified || entry.Classification == StatementClassification.None).ToList();
        _toggledCount = toggled.Count;
        Table.Load(toggled.Select(entry => new StatementRowViewModel(entry)));

        var credits = listed.Where(entry => entry.Kind == StatementEntryKind.Credit).Sum(entry => entry.Amount);
        var debits = listed.Where(entry => entry.Kind == StatementEntryKind.Debit).Sum(entry => entry.Amount);
        var unclassified = listed.Count(entry => entry.Classification == StatementClassification.None);
        Summary = listed.Count == 0
            ? string.Empty
            : $"{listed.Count} movimento(s) · Créditos {MoneyText.Format(credits)} · Débitos {MoneyText.Format(debits)} · {unclassified} sem classificação";

        OnPropertyChanged(nameof(HasCompany));
        OnPropertyChanged(nameof(HasNoCompany));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(CanReconcile));
        OnPropertyChanged(nameof(ShowEmptyNotice));
        OnPropertyChanged(nameof(ShowNoResultsNotice));
        OnPropertyChanged(nameof(ShowNoMatchesNotice));
        OnPropertyChanged(nameof(Summary));
    }

    [RelayCommand]
    private async Task ReconcileAsync()
    {
        var company = selection.Company;

        if (company is null || _period is null || IsRunning)
        {
            return;
        }

        IsRunning = true;
        ReconciliationSummary summary;

        try
        {
            summary = await reconciliation.RunAsync(company, _period);
        }
        catch (AccountingTablesException exception)
        {
            await dialogs.ShowErrorAsync("Revise as configurações", exception.Message);
            return;
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível conciliar o extrato.");
            return;
        }
        finally
        {
            IsRunning = false;
        }

        await notifications.PublishAsync(
            summary.Unclassified == 0 ? NotificationKind.Success : NotificationKind.Warning,
            "Conciliação concluída",
            $"{summary.Total} movimento(s): {summary.CustomerReceipts} recebimento(s), {summary.SupplierPayments} pagamento(s), {summary.ByRule} por regra, {summary.Unclassified} sem classificação. {summary.JournalEntries} lançamento(s) sugerido(s).");
        await RefreshAsync();
    }

    private void OnSelectionChanged() => ApplyFilter();

    private void ApplyFilter()
    {
        Table.ResetPage();
        Table.NotifyFilters();
        _ = RefreshAsync();
    }

    private TableViewModel<StatementRowViewModel> CreateTable()
    {
        var table = new TableViewModel<StatementRowViewModel>(
            new Dictionary<string, Func<StatementRowViewModel, object>>
            {
                ["Entry.Date"] = row => row.Entry.Date,
                [nameof(StatementRowViewModel.Description)] = row => row.Description,
                [nameof(StatementRowViewModel.KindText)] = row => row.KindText,
                [nameof(StatementRowViewModel.SignedAmount)] = row => row.SignedAmount,
                [nameof(StatementRowViewModel.CategoryText)] = row => row.CategoryText,
                [nameof(StatementRowViewModel.AccountText)] = row => row.AccountText,
                [nameof(StatementRowViewModel.SourceText)] = row => row.SourceText
            },
            row => [row.DateText, row.Description, row.KindText, row.AmountText, MoneyText.Plain(row.Entry.Amount), row.CategoryText, row.AccountText, row.SourceText],
            new DateColumn<StatementRowViewModel>("Data", row => row.Entry.Date));
        table.Add(new ExtraFilter(() => OnlyUnclassified, () => OnlyUnclassified = false));
        table.Filtered += () =>
        {
            OnPropertyChanged(nameof(HasRows));
            OnPropertyChanged(nameof(ShowNoMatchesNotice));
        };
        return table;
    }

    private Task FailAsync(Exception exception, string message)
    {
        Trace.TraceError(exception.ToString());
        return dialogs.ShowErrorAsync("Algo deu errado", $"{message} Tente novamente; se o problema continuar, feche e abra o aplicativo.");
    }

    partial void OnOnlyUnclassifiedChanged(bool value) => ApplyFilter();
}
