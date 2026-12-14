using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Selection;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class JournalViewModel(
    WorkSelection selection,
    PeriodService periods,
    ReconciliationService reconciliation,
    IAccountingTablesProvider tablesProvider,
    IDialogService dialogs,
    NotificationService notifications) : FormPageViewModel<JournalFormViewModel>(dialogs)
{
    private TableViewModel<JournalRowViewModel>? _table;
    private int _toggledCount;
    private int _refreshVersion;
    private bool _isLoaded;
    private bool _isSubscribed;
    private Period? _period;

    public override string Title => "Lançamentos";

    public override bool RequiresSelection => true;

    public TableViewModel<JournalRowViewModel> Table => _table ??= CreateTable();

    public ObservableCollection<JournalRowViewModel> Rows => Table.Rows;

    public bool HasCompany => selection.Company is not null;

    public bool HasNoCompany => !HasCompany;

    public bool HasRows => Rows.Count > 0;

    public bool ShowEmptyNotice => _isLoaded && HasCompany && !_hasEntries;

    public bool ShowNoResultsNotice => _isLoaded && HasCompany && _hasEntries && _toggledCount == 0;

    public bool ShowNoMatchesNotice => _isLoaded && HasCompany && _toggledCount > 0 && Table.TotalCount == 0;

    public string Subtitle => selection.Company is null
        ? string.Empty
        : $"{selection.Company.LegalName.Trim()} · {selection.Period.Month:00}/{selection.Period.Year}";

    public string Summary { get; private set; } = string.Empty;

    private bool _hasEntries;

    [ObservableProperty]
    private bool _onlyPending;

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
        IReadOnlyList<JournalEntry> listed = [];
        IReadOnlyDictionary<string, string> names = new Dictionary<string, string>();
        Period? period = null;

        if (company is not null)
        {
            try
            {
                period = await periods.EnsureAsync(company.Id, selection.Period);
                listed = await reconciliation.ListJournalAsync(period.Id);
                names = await LoadNamesAsync();
            }
            catch (Exception exception)
            {
                if (version == _refreshVersion)
                {
                    await FailAsync(exception, "Não foi possível carregar os lançamentos.");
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
        var toggled = listed.Where(entry => !OnlyPending || !entry.IsReviewed).ToList();
        _toggledCount = toggled.Count;
        Table.Load(toggled.Select(entry => new JournalRowViewModel(entry, Describe(names, entry.DebitAccount), Describe(names, entry.CreditAccount), ConfirmAsync, UnconfirmAsync, OpenFormAsync, RestoreAsync)));

        var confirmed = listed.Count(entry => entry.IsReviewed);
        var adjusted = listed.Count(entry => !entry.IsReviewed && !entry.IsSuggested);
        Summary = listed.Count == 0
            ? string.Empty
            : $"{listed.Count} lançamento(s) · {confirmed} confirmado(s) · {listed.Count - confirmed - adjusted} sugerido(s)" + (adjusted > 0 ? $" · {adjusted} ajustado(s)" : string.Empty);

        OnPropertyChanged(nameof(HasCompany));
        OnPropertyChanged(nameof(HasNoCompany));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(ShowEmptyNotice));
        OnPropertyChanged(nameof(ShowNoResultsNotice));
        OnPropertyChanged(nameof(ShowNoMatchesNotice));
        OnPropertyChanged(nameof(Summary));
    }

    private async Task<IReadOnlyDictionary<string, string>> LoadNamesAsync()
    {
        try
        {
            return (await tablesProvider.LoadAsync()).Accounts.ToDictionary(account => account.Code, account => account.Name);
        }
        catch (AccountingTablesException)
        {
            return new Dictionary<string, string>();
        }
    }

    private static string Describe(IReadOnlyDictionary<string, string> names, string code) =>
        names.TryGetValue(code, out var name) ? $"{code} · {name}" : code;

    private Task ConfirmAsync(JournalRowViewModel row) => ChangeAsync(row, true);

    private Task UnconfirmAsync(JournalRowViewModel row) => ChangeAsync(row, false);

    private async Task ChangeAsync(JournalRowViewModel row, bool isReviewed)
    {
        try
        {
            await reconciliation.ConfirmAsync(row.Id, isReviewed);
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível alterar o lançamento.");
            return;
        }

        await RefreshAsync();
    }

    protected override async Task SaveAsync()
    {
        if (Form is not { } form)
        {
            return;
        }

        try
        {
            var result = await reconciliation.EditAsync(form.Id, form.SelectedDebit?.Code ?? string.Empty, form.SelectedCredit?.Code ?? string.Empty, form.Description, form.Note);

            if (!result.IsSuccess)
            {
                string? Find(string field) => result.Errors.FirstOrDefault(error => error.Field == field)?.Message;

                form.DebitError = Find(nameof(JournalEntry.DebitAccount));
                form.CreditError = Find(nameof(JournalEntry.CreditAccount));
                form.DescriptionError = Find(nameof(JournalEntry.Description));
                form.NoteError = Find(nameof(JournalEntry.Note));

                if (Find(string.Empty) is { } refusal)
                {
                    await notifications.PublishAsync(NotificationKind.Warning, "Lançamento não alterado", refusal);
                }

                return;
            }
        }
        catch (AccountingTablesException exception)
        {
            await Dialogs.ShowErrorAsync("Revise as configurações", exception.Message);
            return;
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível salvar o lançamento.");
            return;
        }

        Form = null;
        await notifications.PublishAsync(NotificationKind.Success, "Lançamento atualizado", form.Description.Trim());
        await RefreshAsync();
    }

    private async Task OpenFormAsync(JournalRowViewModel row)
    {
        try
        {
            var tables = await tablesProvider.LoadAsync();
            Form = new JournalFormViewModel(row, AccountOption.List(tables.Accounts, row.Entry.DebitAccount, row.Entry.CreditAccount), Subtitle);
        }
        catch (AccountingTablesException exception)
        {
            await Dialogs.ShowErrorAsync("Revise as configurações", exception.Message);
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível abrir o lançamento.");
        }
    }

    private async Task RestoreAsync(JournalRowViewModel row)
    {
        if (selection.Company is not { } company || _period is not { } period
            || !await Dialogs.ConfirmAsync("Desfazer o ajuste?", "As contas, o histórico e a observação que você alterou voltam ao que o aplicativo sugere.", "Desfazer", "Manter"))
        {
            return;
        }

        try
        {
            var result = await reconciliation.RestoreAsync(company, period, row.Id);

            if (!result.IsSuccess)
            {
                await notifications.PublishAsync(NotificationKind.Warning, "Ajuste mantido", result.Errors[0].Message);
                return;
            }
        }
        catch (AccountingTablesException exception)
        {
            await Dialogs.ShowErrorAsync("Revise as configurações", exception.Message);
            return;
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível desfazer o ajuste.");
            return;
        }

        await RefreshAsync();
    }

    private void OnSelectionChanged() => ApplyFilter();

    partial void OnOnlyPendingChanged(bool value) => ApplyFilter();

    private void ApplyFilter()
    {
        Table.ResetPage();
        Table.NotifyFilters();
        _ = RefreshAsync();
    }

    private TableViewModel<JournalRowViewModel> CreateTable()
    {
        var table = new TableViewModel<JournalRowViewModel>(
            new Dictionary<string, Func<JournalRowViewModel, object>>
            {
                ["Entry.Date"] = row => row.Entry.Date,
                [nameof(JournalRowViewModel.DebitText)] = row => row.DebitText,
                [nameof(JournalRowViewModel.CreditText)] = row => row.CreditText,
                ["Entry.Amount"] = row => row.Entry.Amount,
                [nameof(JournalRowViewModel.Description)] = row => row.Description,
                [nameof(JournalRowViewModel.StatusText)] = row => row.StatusText
            },
            row => [row.DateText, row.DebitText, row.CreditText, row.Description, row.AmountText, MoneyText.Plain(row.Entry.Amount), row.StatusText],
            new DateColumn<JournalRowViewModel>("Data", row => row.Entry.Date));
        table.Add(new ExtraFilter(() => OnlyPending, () => OnlyPending = false));
        table.Filtered += () =>
        {
            OnPropertyChanged(nameof(HasRows));
            OnPropertyChanged(nameof(ShowNoMatchesNotice));
        };
        return table;
    }
}
