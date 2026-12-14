using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using ContabilDesk.UI.Controls;
using ContabilDesk.UI.ViewModels;
using ContabilDesk.UI.Views;

namespace ContabilDesk.UI.Tests.Views;

public class SelectionBarViewTests
{
    private readonly TestContext _context = new();

    private async Task<(MainWindow Window, ComboBox Months, ComboBox Years)> ShowAsync()
    {
        await _context.AddCompanyAsync();
        var window = new MainWindow { DataContext = _context.MainWindow };
        window.Show();
        await _context.MainWindow.StartAsync();
        await _context.MainWindow.NavigateAsync(PageKeys.Period, "Competência");
        Dispatcher.UIThread.RunJobs();
        var combos = window.GetVisualDescendants().OfType<SelectionBarView>().Single().GetVisualDescendants().OfType<ComboBox>().ToList();
        return (window, combos[0], combos[1]);
    }

    private static async Task SettleAsync()
    {
        for (var index = 0; index < 5; index++)
        {
            await Task.Delay(20, Xunit.TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public async Task CompanyIsChosenInAListWithSearch()
    {
        var (window, _, _) = await ShowAsync();

        var company = window.GetVisualDescendants().OfType<SelectionBarView>().Single().GetVisualDescendants().OfType<SearchSelect>().Single();

        var before = company.Text;

        company.SelectedItem = _context.SelectionBar.Companies.Single();
        await SettleAsync();

        company.ItemsSource.Should().BeSameAs(_context.SelectionBar.Companies);
        before.Should().Be("Selecione a empresa");
        company.Text.Should().StartWith(_context.Selection.Company!.LegalName);
    }

    [AvaloniaFact]
    public async Task ChangingTheYear_KeepsTheYearAndMonthSelectedInTheCombos()
    {
        var (_, months, years) = await ShowAsync();
        years.SelectedItem.Should().Be(2026);

        years.SelectedItem = 2025;
        await SettleAsync();

        years.SelectedItem.Should().Be(2025);
        months.SelectedItem.Should().BeOfType<MonthOption>().Which.Number.Should().Be(11);
        _context.SelectionBar.SelectedYear.Should().Be(2025);
        _context.Selection.Period.Year.Should().Be(2025);
    }

    [AvaloniaFact]
    public async Task ChangingTheMonth_KeepsTheMonthAndYearSelectedInTheCombos()
    {
        var (_, months, years) = await ShowAsync();

        months.SelectedItem = MonthOption.All[2];
        await SettleAsync();

        months.SelectedItem.Should().BeOfType<MonthOption>().Which.Number.Should().Be(3);
        years.SelectedItem.Should().Be(2026);
    }

    [AvaloniaFact]
    public async Task ArrowButtons_KeepEveryComboSelectedAcrossTheYearBoundary()
    {
        var (_, months, years) = await ShowAsync();
        await _context.Selection.SelectPeriodAsync(new ContabilDesk.Core.Periods.YearMonth(2026, 1));
        await SettleAsync();

        _context.SelectionBar.PreviousPeriodCommand.Execute(null);
        await SettleAsync();

        years.SelectedItem.Should().Be(2025);
        months.SelectedItem.Should().BeOfType<MonthOption>().Which.Number.Should().Be(12);
    }
}
