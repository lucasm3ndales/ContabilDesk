using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Issues;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Selection;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class IssuesViewModel(
    WorkSelection selection,
    PeriodService periods,
    IssueService issues,
    IDialogService dialogs,
    NotificationService notifications) : FormPageViewModel<IssueFormViewModel>(dialogs)
{
    private TableViewModel<IssueRowViewModel>? _table;
    private IReadOnlyList<Issue> _listed = [];
    private int _refreshVersion;
    private bool _isLoaded;
    private bool _isSubscribed;

    public override string Title => "Pendências";

    public override bool RequiresSelection => true;

    public TableViewModel<IssueRowViewModel> Table => _table ??= CreateTable();

    public ObservableCollection<IssueRowViewModel> Rows => Table.Rows;

    public IReadOnlyList<SeverityOption> SeverityFilters => SeverityOption.Filter;

    public IReadOnlyList<AreaOption> AreaFilters => AreaOption.Filter;

    public bool HasCompany => selection.Company is not null;

    public bool HasNoCompany => !HasCompany;

    public bool HasRows => Rows.Count > 0;

    public bool ShowEmptyNotice => _isLoaded && HasCompany && _listed.Count == 0;

    public bool ShowNoResultsNotice => _isLoaded && HasCompany && _listed.Count > 0 && Table.TotalCount == 0;

    public string Subtitle => selection.Company is null
        ? string.Empty
        : $"{selection.Company.LegalName.Trim()} · {selection.Period.Month:00}/{selection.Period.Year}";

    public string Summary { get; private set; } = string.Empty;

    [ObservableProperty]
    private SeverityOption _selectedSeverityFilter = SeverityOption.Any;

    [ObservableProperty]
    private AreaOption _selectedAreaFilter = AreaOption.Any;

    [ObservableProperty]
    private bool _onlyOpen;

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
        IReadOnlyList<Issue> listed = [];

        if (company is not null)
        {
            try
            {
                var period = await periods.EnsureAsync(company.Id, selection.Period);
                listed = await issues.ListAsync(period.Id);
            }
            catch (Exception exception)
            {
                if (version == _refreshVersion)
                {
                    await FailAsync(exception, "Não foi possível carregar as pendências.");
                }

                return;
            }
        }

        if (version != _refreshVersion)
        {
            return;
        }

        _isLoaded = true;
        _listed = listed;
        var filtered = listed
            .Where(issue => SelectedSeverityFilter.Value is null || issue.Severity == SelectedSeverityFilter.Value)
            .Where(issue => SelectedAreaFilter.Value is null || issue.Area == SelectedAreaFilter.Value)
            .Where(issue => !OnlyOpen || !issue.IsReviewed)
            .OrderBy(issue => issue.Severity)
            .ThenByDescending(issue => issue.Id)
            .ToList();
        Table.Load(filtered.Select(issue => new IssueRowViewModel(issue, Open, ToggleAsync)));

        UpdateSummary();

        OnPropertyChanged(nameof(HasCompany));
        OnPropertyChanged(nameof(HasNoCompany));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(ShowEmptyNotice));
        OnPropertyChanged(nameof(ShowNoResultsNotice));
    }

    private void UpdateSummary()
    {
        var open = _listed.Count(issue => !issue.IsReviewed);
        Summary = _listed.Count == 0 ? string.Empty : $"{_listed.Count} pendência(s) · {open} em aberto · {_listed.Count - open} revisada(s)";
        OnPropertyChanged(nameof(Summary));
    }

    protected override async Task SaveAsync()
    {
        if (Form is not { } form)
        {
            return;
        }

        try
        {
            var result = await issues.SaveAsync(form.Id, form.IsReviewed, form.Note);

            if (!result.IsSuccess)
            {
                form.NoteError = result.Errors.FirstOrDefault(error => error.Field == nameof(Issue.Note))?.Message;

                if (form.NoteError is null)
                {
                    await notifications.PublishAsync(NotificationKind.Warning, "Pendência não salva", result.Errors[0].Message);
                }

                return;
            }
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível salvar a pendência.");
            return;
        }

        Form = null;
        await notifications.PublishAsync(NotificationKind.Success, "Pendência atualizada", form.Description);
        await RefreshAsync();
    }

    private void Open(IssueRowViewModel row) => Form = new IssueFormViewModel(row.Issue, Subtitle);

    private async Task ToggleAsync(IssueRowViewModel row)
    {
        var isReviewed = !row.IsReviewed;

        try
        {
            await issues.SetReviewedAsync(row.Issue.Id, isReviewed);
        }
        catch (Exception exception)
        {
            await FailAsync(exception, "Não foi possível alterar a pendência.");
            await RefreshAsync();
            return;
        }

        row.Mark(isReviewed);
        UpdateSummary();
    }

    private void OnSelectionChanged() => ApplyFilter();

    partial void OnSelectedSeverityFilterChanged(SeverityOption value) => ApplyFilter();

    partial void OnSelectedAreaFilterChanged(AreaOption value) => ApplyFilter();

    partial void OnOnlyOpenChanged(bool value) => ApplyFilter();

    private void ApplyFilter()
    {
        Table.ResetPage();
        Table.NotifyFilters();
        _ = RefreshAsync();
    }

    private TableViewModel<IssueRowViewModel> CreateTable()
    {
        var table = new TableViewModel<IssueRowViewModel>(
            new Dictionary<string, Func<IssueRowViewModel, object>>
            {
                [nameof(IssueRowViewModel.IsReviewed)] = row => row.IsReviewed,
                ["Issue.Severity"] = row => (int)row.Issue.Severity,
                [nameof(IssueRowViewModel.AreaText)] = row => row.AreaText,
                [nameof(IssueRowViewModel.Description)] = row => row.Description,
                [nameof(IssueRowViewModel.Note)] = row => row.Note
            },
            row => [row.Description, row.Note, row.AreaText, row.SeverityText, row.SituationText]);
        table.Add(new ExtraFilter(() => SelectedSeverityFilter != SeverityOption.Any, () => SelectedSeverityFilter = SeverityOption.Any));
        table.Add(new ExtraFilter(() => SelectedAreaFilter != AreaOption.Any, () => SelectedAreaFilter = AreaOption.Any));
        table.Add(new ExtraFilter(() => OnlyOpen, () => OnlyOpen = false));
        table.Filtered += () =>
        {
            OnPropertyChanged(nameof(HasRows));
            OnPropertyChanged(nameof(ShowNoResultsNotice));
        };
        return table;
    }
}
