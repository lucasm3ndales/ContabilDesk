using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Issues;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Selection;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class InvoicesViewModel(
    WorkSelection selection,
    PeriodService periods,
    InvoiceService invoices,
    IssueService issueService,
    IDialogService dialogs) : PageViewModel
{
    private const int MaxListedIssues = 3;

    private TableViewModel<InvoiceRowViewModel>? _table;
    private int _listedCount;
    private int _refreshVersion;
    private bool _isLoaded;
    private bool _isSubscribed;

    public override string Title => "Notas fiscais";

    public override bool RequiresSelection => true;

    public TableViewModel<InvoiceRowViewModel> Table => _table ??= CreateTable();

    public ObservableCollection<InvoiceRowViewModel> Rows => Table.Rows;

    public IReadOnlyList<DirectionOption> DirectionFilters => DirectionOption.Filter;

    public bool HasCompany => selection.Company is not null;

    public bool HasNoCompany => !HasCompany;

    public bool HasRows => Rows.Count > 0;

    public bool ShowEmptyNotice => _isLoaded && HasCompany && _listedCount == 0;

    public bool ShowNoResultsNotice => _isLoaded && HasCompany && _listedCount > 0 && Table.TotalCount == 0;

    public string Subtitle => selection.Company is null
        ? string.Empty
        : $"{selection.Company.LegalName.Trim()} · {selection.Period.Month:00}/{selection.Period.Year}";

    public string Summary { get; private set; } = string.Empty;

    public bool HasIssues => IssuesMessage.Length > 0;

    public string IssuesTitle { get; private set; } = string.Empty;

    public string IssuesMessage { get; private set; } = string.Empty;

    [ObservableProperty]
    private DirectionOption _selectedDirectionFilter = DirectionOption.Any;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListing))]
    [NotifyPropertyChangedFor(nameof(IsShowingDetail))]
    private InvoiceDetailViewModel? _detail;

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
        IReadOnlyList<Invoice> listed = [];
        IReadOnlyList<Issue> issues = [];

        if (company is not null)
        {
            try
            {
                var period = await periods.EnsureAsync(company.Id, selection.Period);
                listed = await invoices.ListAsync(period.Id);
                issues = (await issueService.ListAsync(period.Id)).Where(issue => !issue.IsReviewed && issue.Area == IssueArea.Fiscal).ToList();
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
        _listedCount = listed.Count;
        Table.Load(listed
            .Where(invoice => SelectedDirectionFilter.Value is null || invoice.Direction == SelectedDirectionFilter.Value)
            .Select(invoice => new InvoiceRowViewModel(invoice, Open)));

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

    private void Open(InvoiceRowViewModel row) => Detail = new InvoiceDetailViewModel(row, () => Detail = null);

    private void OnSelectionChanged()
    {
        Detail = null;
        ApplyFilter();
    }

    partial void OnSelectedDirectionFilterChanged(DirectionOption value) => ApplyFilter();

    private void ApplyFilter()
    {
        Table.ResetPage();
        Table.NotifyFilters();
        _ = RefreshAsync();
    }

    private TableViewModel<InvoiceRowViewModel> CreateTable()
    {
        var table = new TableViewModel<InvoiceRowViewModel>(
            new Dictionary<string, Func<InvoiceRowViewModel, object>>
            {
                [nameof(InvoiceRowViewModel.DirectionText)] = row => row.DirectionText,
                [nameof(InvoiceRowViewModel.KindText)] = row => row.KindText,
                ["Invoice.Number"] = row => row.Invoice.Number,
                ["Invoice.IssuedAt"] = row => row.Invoice.IssuedAt,
                [nameof(InvoiceRowViewModel.IssuerText)] = row => row.IssuerText,
                [nameof(InvoiceRowViewModel.RecipientText)] = row => row.RecipientText,
                ["Invoice.TotalAmount"] = row => row.Invoice.TotalAmount,
                [nameof(InvoiceRowViewModel.TaxAmount)] = row => row.TaxAmount,
                ["Invoice.Items.Count"] = row => row.Invoice.Items.Count
            },
            row => [row.NumberText, row.KindText, row.DirectionText, row.IssuedText, row.IssuerText, row.RecipientText,
                row.Invoice.IssuerCnpj, row.Invoice.RecipientCnpj, row.TotalText, MoneyText.Plain(row.Invoice.TotalAmount)],
            new DateColumn<InvoiceRowViewModel>("Emissão", row => row.Invoice.IssuedAt));
        table.Add(new ExtraFilter(() => SelectedDirectionFilter != DirectionOption.Any, () => SelectedDirectionFilter = DirectionOption.Any));
        table.Filtered += () =>
        {
            OnPropertyChanged(nameof(HasRows));
            OnPropertyChanged(nameof(ShowNoResultsNotice));
        };
        return table;
    }
}
