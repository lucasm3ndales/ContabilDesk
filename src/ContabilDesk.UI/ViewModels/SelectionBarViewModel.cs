using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Selection;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class SelectionBarViewModel : ObservableObject
{
    private const int YearsBefore = 8;
    private const int YearsAfter = 1;

    private readonly WorkSelection _selection;
    private readonly CompanyService _companyService;
    private readonly TimeProvider _timeProvider;
    private bool _isSyncing;

    public SelectionBarViewModel(WorkSelection selection, CompanyService companyService, TimeProvider timeProvider)
    {
        _selection = selection;
        _companyService = companyService;
        _timeProvider = timeProvider;
        _selection.Changed += Sync;
    }

    public ObservableCollection<CompanyOption> Companies { get; } = [];

    public IReadOnlyList<MonthOption> Months => MonthOption.All;

    public ObservableCollection<int> Years { get; } = [];

    public bool HasCompanies => Companies.Count > 0;

    public bool HasNoCompanies => Companies.Count == 0;

    [ObservableProperty]
    private ICommand? _openCompaniesCommand;

    [ObservableProperty]
    private CompanyOption? _selectedCompany;

    [ObservableProperty]
    private MonthOption? _selectedMonth;

    [ObservableProperty]
    private int? _selectedYear;

    public async Task RefreshAsync()
    {
        await _selection.RevalidateAsync();
        var companies = await _companyService.ListAsync(new CompanyFilter());

        _isSyncing = true;
        Companies.Clear();

        foreach (var company in companies)
        {
            Companies.Add(new CompanyOption(company));
        }

        _isSyncing = false;

        OnPropertyChanged(nameof(HasCompanies));
        OnPropertyChanged(nameof(HasNoCompanies));
        Sync();
    }

    [RelayCommand]
    private Task PreviousPeriod() => _selection.SelectPeriodAsync(_selection.Period.AddMonths(-1));

    [RelayCommand]
    private Task NextPeriod() => _selection.SelectPeriodAsync(_selection.Period.AddMonths(1));

    partial void OnSelectedCompanyChanged(CompanyOption? value)
    {
        if (!_isSyncing)
        {
            _ = _selection.SelectCompanyAsync(value?.Company);
        }
    }

    partial void OnSelectedMonthChanged(MonthOption? value) => ApplyPeriod();

    partial void OnSelectedYearChanged(int? value) => ApplyPeriod();

    private void ApplyPeriod()
    {
        if (_isSyncing || SelectedMonth is null || SelectedYear is null)
        {
            return;
        }

        _ = _selection.SelectPeriodAsync(new YearMonth(SelectedYear.Value, SelectedMonth.Number));
    }

    private void Sync()
    {
        _isSyncing = true;

        var period = _selection.Period;
        var currentYear = _timeProvider.GetLocalNow().Year;
        var first = Math.Min(currentYear - YearsBefore, period.Year);
        var last = Math.Max(currentYear + YearsAfter, period.Year);

        SyncYears(first, last);

        SelectedCompany = Companies.FirstOrDefault(option => option.Id == _selection.Company?.Id);
        SelectedMonth = MonthOption.All[period.Month - 1];
        SelectedYear = period.Year;

        _isSyncing = false;
    }

    private void SyncYears(int first, int last)
    {
        var wanted = Enumerable.Range(first, last - first + 1).Reverse().ToList();

        for (var index = Years.Count - 1; index >= 0; index--)
        {
            if (!wanted.Contains(Years[index]))
            {
                Years.RemoveAt(index);
            }
        }

        for (var index = 0; index < wanted.Count; index++)
        {
            if (index >= Years.Count || Years[index] != wanted[index])
            {
                Years.Insert(index, wanted[index]);
            }
        }
    }
}
