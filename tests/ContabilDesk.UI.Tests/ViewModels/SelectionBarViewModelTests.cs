using AwesomeAssertions;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Settings;
using ContabilDesk.UI.ViewModels;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.UI.Tests.ViewModels;

public class SelectionBarViewModelTests
{
    private readonly TestContext _context = new();

    private SelectionBarViewModel Bar => _context.SelectionBar;

    private async Task StartAsync()
    {
        await _context.Selection.InitializeAsync();
        await Bar.RefreshAsync();
    }

    [Fact]
    public async Task Refresh_WithoutCompaniesShowsEmptyState()
    {
        await StartAsync();

        Bar.HasNoCompanies.Should().BeTrue();
        Bar.HasCompanies.Should().BeFalse();
        Bar.SelectedCompany.Should().BeNull();
    }

    [Fact]
    public async Task Refresh_ListsActiveCompaniesAndDefaultsToPreviousMonth()
    {
        await _context.AddCompanyAsync();
        await _context.AddCompanyAsync("12ABC34501DE35", "Metalúrgica");
        var inactive = await _context.AddCompanyAsync("90000102000108", "Clínica");
        await _context.CompanyService.SetActiveAsync(inactive.Id, false);

        await StartAsync();

        Bar.Companies.Select(option => option.Company.LegalName).Should().Equal("Metalúrgica", "Padaria Pão Quente Ltda");
        Bar.SelectedCompany.Should().BeNull();
        Bar.SelectedMonth!.Number.Should().Be(11);
        Bar.SelectedYear.Should().Be(2026);
    }

    [Fact]
    public async Task Refresh_RestoresStoredCompanyAndPeriod()
    {
        var company = await _context.AddCompanyAsync();
        await _context.Settings.SetAsync(SettingKeys.SelectedCompany, company.Id.ToString());
        await _context.Settings.SetAsync(SettingKeys.SelectedPeriod, "2026-03");

        await StartAsync();

        Bar.SelectedCompany!.Id.Should().Be(company.Id);
        Bar.SelectedMonth!.Number.Should().Be(3);
        Bar.SelectedYear.Should().Be(2026);
    }

    [Fact]
    public async Task ChoosingCompany_UpdatesSelectionAndPersists()
    {
        var company = await _context.AddCompanyAsync();
        await StartAsync();

        Bar.SelectedCompany = Bar.Companies.Single();

        _context.Selection.Company!.Id.Should().Be(company.Id);
        _context.Settings.Values[SettingKeys.SelectedCompany].Should().Be(company.Id.ToString());
    }

    [Fact]
    public async Task ChoosingMonthAndYear_UpdatesPeriodAndPersists()
    {
        await StartAsync();

        Bar.SelectedMonth = MonthOption.All[1];
        Bar.SelectedYear = 2025;

        _context.Selection.Period.Should().Be(new YearMonth(2025, 2));
        _context.Settings.Values[SettingKeys.SelectedPeriod].Should().Be("2025-02");
    }

    [Fact]
    public async Task PreviousAndNextPeriod_MoveAcrossYearBoundary()
    {
        await _context.Settings.SetAsync(SettingKeys.SelectedPeriod, "2026-01");
        await StartAsync();

        await Bar.PreviousPeriodCommand.ExecuteAsync(null);

        Bar.SelectedMonth!.Number.Should().Be(12);
        Bar.SelectedYear.Should().Be(2025);

        await Bar.NextPeriodCommand.ExecuteAsync(null);

        Bar.SelectedMonth!.Number.Should().Be(1);
        Bar.SelectedYear.Should().Be(2026);
    }

    [Fact]
    public async Task Years_CoverRecentYearsAndStoredPeriodOutsideRange()
    {
        await _context.Settings.SetAsync(SettingKeys.SelectedPeriod, "2005-06");

        await StartAsync();

        Bar.Years.Should().Contain([2027, 2026, 2018, 2005]);
        Bar.Years.First().Should().Be(2027);
        Bar.SelectedYear.Should().Be(2005);
    }

    [Fact]
    public async Task Refresh_ClearsSelectionOfCompanyThatBecameInactive()
    {
        var company = await _context.AddCompanyAsync();
        await StartAsync();
        Bar.SelectedCompany = Bar.Companies.Single();
        await _context.CompanyService.SetActiveAsync(company.Id, false);

        await Bar.RefreshAsync();

        Bar.SelectedCompany.Should().BeNull();
        Bar.HasNoCompanies.Should().BeTrue();
        _context.Settings.Values.Should().NotContainKey(SettingKeys.SelectedCompany);
    }

    [Fact]
    public async Task ChangingTheYear_DoesNotRebuildTheYearList()
    {
        await StartAsync();
        var changes = 0;
        Bar.Years.CollectionChanged += (_, _) => changes++;

        Bar.SelectedYear = 2025;
        Bar.SelectedMonth = MonthOption.All[2];
        await _context.Selection.SelectPeriodAsync(new YearMonth(2024, 5));

        changes.Should().Be(0);
        Bar.SelectedYear.Should().Be(2024);
        Bar.SelectedMonth!.Number.Should().Be(5);
    }

    [Fact]
    public async Task PeriodOutsideTheRange_ExtendsTheListInPlaceAndShrinksItWhenLeaving()
    {
        await StartAsync();
        var snapshot = Bar.Years.ToList();

        await _context.Selection.SelectPeriodAsync(new YearMonth(2005, 3));
        Bar.Years.Should().Equal(Enumerable.Range(2005, 2027 - 2005 + 1).Reverse());
        Bar.SelectedYear.Should().Be(2005);

        await _context.Selection.SelectPeriodAsync(new YearMonth(2026, 3));
        Bar.Years.Should().Equal(snapshot);
        Bar.SelectedYear.Should().Be(2026);
    }

    [Fact]
    public async Task Years_AreAlwaysDescendingWithoutDuplicates()
    {
        await StartAsync();

        foreach (var year in new[] { 2010, 2030, 2026, 2001 })
        {
            await _context.Selection.SelectPeriodAsync(new YearMonth(year, 1));
            Bar.Years.Should().BeInDescendingOrder().And.OnlyHaveUniqueItems();
            Bar.Years.Should().Contain(year);
        }
    }
}
