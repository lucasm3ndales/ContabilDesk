using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Selection;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class JournalViewModel(
    WorkSelection selection,
    PeriodService periods,
    ReconciliationService reconciliation,
    IAccountingTablesProvider tablesProvider,
    IDialogService dialogs) : PageViewModel
{
    private int _refreshVersion;
    private bool _isLoaded;
    private bool _isSubscribed;

    public override string Title => "Lançamentos";

    public override bool RequiresSelection => true;

    public ObservableCollection<JournalRowViewModel> Rows { get; } = [];

    public bool HasCompany => selection.Company is not null;

    public bool HasNoCompany => !HasCompany;

    public bool HasRows => Rows.Count > 0;

    public bool ShowEmptyNotice => _isLoaded && HasCompany && !_hasEntries;

    public bool ShowNoResultsNotice => _isLoaded && HasCompany && _hasEntries && Rows.Count == 0;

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
        IReadOnlyList<JournalEntry> listed = [];
        IReadOnlyDictionary<string, string> names = new Dictionary<string, string>();

        if (company is not null)
        {
            try
            {
                var period = await periods.EnsureAsync(company.Id, selection.Period);
                listed = await reconciliation.ListJournalAsync(period.Id);
                names = await LoadNamesAsync();
            }
            catch (Exception exception)
            {
                if (version == _refreshVersion)
                {
                    Trace.TraceError(exception.ToString());
                    await dialogs.ShowErrorAsync("Algo deu errado", "Não foi possível carregar os lançamentos. Tente novamente; se o problema continuar, feche e abra o aplicativo.");
                }

                return;
            }
        }

        if (version != _refreshVersion)
        {
            return;
        }

        _isLoaded = true;
        _hasEntries = listed.Count > 0;
        Rows.Clear();

        foreach (var entry in listed.Where(entry => !OnlyPending || !entry.IsReviewed))
        {
            Rows.Add(new JournalRowViewModel(entry, Describe(names, entry.DebitAccount), Describe(names, entry.CreditAccount), ConfirmAsync, UnconfirmAsync));
        }

        var confirmed = listed.Count(entry => entry.IsReviewed);
        Summary = listed.Count == 0 ? string.Empty : $"{listed.Count} lançamento(s) · {confirmed} confirmado(s) · {listed.Count - confirmed} sugerido(s)";

        OnPropertyChanged(nameof(HasCompany));
        OnPropertyChanged(nameof(HasNoCompany));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(ShowEmptyNotice));
        OnPropertyChanged(nameof(ShowNoResultsNotice));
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
            Trace.TraceError(exception.ToString());
            await dialogs.ShowErrorAsync("Algo deu errado", "Não foi possível alterar o lançamento. Tente novamente; se o problema continuar, feche e abra o aplicativo.");
            return;
        }

        await RefreshAsync();
    }

    private void OnSelectionChanged() => _ = RefreshAsync();

    partial void OnOnlyPendingChanged(bool value) => _ = RefreshAsync();
}
