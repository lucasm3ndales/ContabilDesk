using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Selection;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class InvoicesViewModel(
    WorkSelection selection,
    PeriodService periods,
    InvoiceService invoices,
    IDialogService dialogs) : PageViewModel
{
    private const int MaxListedIssues = 3;

    private int _refreshVersion;
    private bool _isLoaded;
    private bool _isSubscribed;

    public override string Title => "Notas fiscais";

    public override bool RequiresSelection => true;

    public ObservableCollection<InvoiceRowViewModel> Rows { get; } = [];

    public IReadOnlyList<DirectionOption> DirectionFilters => DirectionOption.Filter;

    public bool HasCompany => selection.Company is not null;

    public bool HasNoCompany => !HasCompany;

    public bool HasRows => Rows.Count > 0;

    public bool ShowEmptyNotice => _isLoaded && HasCompany && Rows.Count == 0 && SelectedDirectionFilter.Value is null;

    public bool ShowNoResultsNotice => _isLoaded && HasCompany && Rows.Count == 0 && SelectedDirectionFilter.Value is not null;

    public string Subtitle => selection.Company is null
        ? string.Empty
        : $"{selection.Company.LegalName.Trim()} · {selection.Period.Month:00}/{selection.Period.Year}";

    public string Summary { get; private set; } = string.Empty;

    public bool HasIssues => IssuesMessage.Length > 0;

    public string IssuesTitle { get; private set; } = string.Empty;

    public string IssuesMessage { get; private set; } = string.Empty;

    [ObservableProperty]
    private DirectionOption _selectedDirectionFilter = DirectionOption.Any;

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
        IReadOnlyList<Invoice> listed = [];
        IReadOnlyList<Issue> issues = [];

        if (company is not null)
        {
            try
            {
                var period = await periods.EnsureAsync(company.Id, selection.Period);
                listed = await invoices.ListAsync(period.Id);
                issues = (await invoices.ListIssuesAsync(period.Id)).Where(issue => !issue.IsReviewed).ToList();
            }
            catch (Exception exception)
            {
                if (version == _refreshVersion)
                {
                    Trace.TraceError(exception.ToString());
                    await dialogs.ShowErrorAsync("Algo deu errado", "Não foi possível carregar as notas fiscais. Tente novamente; se o problema continuar, feche e abra o aplicativo.");
                }

                return;
            }
        }

        if (version != _refreshVersion)
        {
            return;
        }

        _isLoaded = true;
        var shown = listed.Where(invoice => SelectedDirectionFilter.Value is null || invoice.Direction == SelectedDirectionFilter.Value).ToList();
        Rows.Clear();

        foreach (var invoice in shown)
        {
            Rows.Add(new InvoiceRowViewModel(invoice));
        }

        var incoming = listed.Where(invoice => invoice.Direction == InvoiceDirection.Incoming).ToList();
        var outgoing = listed.Where(invoice => invoice.Direction == InvoiceDirection.Outgoing).ToList();
        Summary = listed.Count == 0
            ? string.Empty
            : $"{incoming.Count} entrada(s): {MoneyText.Format(incoming.Sum(invoice => invoice.TotalAmount))} · {outgoing.Count} saída(s): {MoneyText.Format(outgoing.Sum(invoice => invoice.TotalAmount))}";
        BuildIssues(issues);

        OnPropertyChanged(nameof(HasCompany));
        OnPropertyChanged(nameof(HasNoCompany));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(ShowEmptyNotice));
        OnPropertyChanged(nameof(ShowNoResultsNotice));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(HasIssues));
        OnPropertyChanged(nameof(IssuesTitle));
        OnPropertyChanged(nameof(IssuesMessage));
    }

    private void BuildIssues(IReadOnlyList<Issue> issues)
    {
        if (issues.Count == 0)
        {
            IssuesTitle = string.Empty;
            IssuesMessage = string.Empty;
            return;
        }

        var lines = issues.Take(MaxListedIssues).Select(issue => issue.Description).ToList();

        if (issues.Count > MaxListedIssues)
        {
            lines.Add($"e mais {issues.Count - MaxListedIssues}.");
        }

        IssuesTitle = issues.Count == 1 ? "1 pendência fiscal nesta competência" : $"{issues.Count} pendências fiscais nesta competência";
        IssuesMessage = string.Join('\n', lines);
    }

    private void OnSelectionChanged() => _ = RefreshAsync();

    partial void OnSelectedDirectionFilterChanged(DirectionOption value) => _ = RefreshAsync();
}
