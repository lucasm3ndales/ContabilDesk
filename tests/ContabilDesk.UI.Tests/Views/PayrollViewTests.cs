using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Logging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using ContabilDesk.Tests.Shared;
using ContabilDesk.UI.Controls;
using ContabilDesk.UI.ViewModels;
using ContabilDesk.UI.Views;
using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Tests.Views;

public sealed class PayrollViewTests : IDisposable
{
    private readonly TestContext _context = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-payview-{Guid.NewGuid():N}");

    public PayrollViewTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private sealed class CapturingSink : ILogSink
    {
        public List<string> Errors { get; } = [];

        public bool IsEnabled(LogEventLevel level, string area) => area == LogArea.Binding && level >= LogEventLevel.Warning;

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate) => Errors.Add(messageTemplate);

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues) =>
            Errors.Add(messageTemplate + " | " + string.Join(" | ", propertyValues.Select(value => value?.ToString())));
    }

    private static void Render()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static List<T> Visible<T>(Visual view) where T : Control =>
        view.GetVisualDescendants().OfType<T>().Where(control => control.IsEffectivelyVisible).ToList();

    private async Task<MainWindow> ShowAsync(bool withSpreadsheet)
    {
        var company = await _context.AddCompanyAsync();
        var window = new MainWindow { DataContext = _context.MainWindow };
        window.Show();
        await _context.MainWindow.StartAsync();
        await _context.Selection.SelectCompanyAsync(company);

        if (withSpreadsheet)
        {
            await _context.Documents.ActivateAsync();
            var path = Path.Combine(_folder, "folha.xlsx");
            await File.WriteAllBytesAsync(path, PayrollSamples.Spreadsheet(
                ["Maria Aparecida dos Santos Oliveira", 123456.78, 10, 5, 0, 0, 0, 500, 1],
                ["João", 2000]));
            await _context.Documents.AddFilesAsync([path]);
            _context.Documents.Deactivate();
        }

        await _context.MainWindow.NavigateAsync(PageKeys.Payroll, "Folha");
        Render();
        return window;
    }

    [AvaloniaFact]
    public async Task PayrollPage_IsSelectedInTheMenuAndShowsTheEmptyNotice()
    {
        var window = await ShowAsync(withSpreadsheet: false);

        window.GetVisualDescendants().OfType<FANavigationView>().Single()
            .SelectedItem.Should().BeOfType<FANavigationViewItem>().Which.Tag.Should().Be(PageKeys.Payroll);
        var view = Visible<PayrollView>(window).Single();
        Visible<Notice>(view).Should().ContainSingle().Which.Title.Should().Be("Nenhuma planilha da folha");
        Visible<IconButton>(view).Single(button => Equals(button.Content, "Recalcular")).IsEffectivelyEnabled.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task PayrollPage_FitsEveryColumnAndKeepsThePagerAboveTheTable()
    {
        var window = await ShowAsync(withSpreadsheet: true);

        var view = Visible<PayrollView>(window).Single();
        var grid = Visible<DataGrid>(view).Single();
        var table = TableSort.GetTable(grid)!;
        grid.Columns.Select(column => column.Header).Should().Equal("Ações", "Funcionário", "Bruto", "INSS", "IRRF", "Transporte", "Líquido", "FGTS");
        grid.Columns.Sum(column => column.ActualWidth).Should().BeLessThanOrEqualTo(grid.Bounds.Width + 1);
        grid.Columns.Skip(1).Should().OnlyContain(column => table.CanSort(column.SortMemberPath));
        Visible<TableToolbar>(view).Single().Table.Should().BeSameAs(table);
        Visible<TablePager>(view).Single().TranslatePoint(default, view)!.Value.Y.Should().BeLessThan(grid.TranslatePoint(default, view)!.Value.Y);
        Visible<IconOnlyButton>(grid).Should().OnlyContain(button => button.Label == "Ver o cálculo");
    }

    [AvaloniaFact]
    public async Task PayrollDetailAndTablesTab_OpenWithoutBindingErrors()
    {
        var sink = new CapturingSink();
        var previous = Logger.Sink;
        Logger.Sink = sink;

        try
        {
            var window = await ShowAsync(withSpreadsheet: true);

            _context.Payroll.Rows[0].OpenCommand.Execute(null);
            Render();
            var view = Visible<PayrollView>(window).Single();
            Visible<IconButton>(view).Should().ContainSingle().Which.IsCancel.Should().BeTrue();
            Visible<TextBlock>(view).Select(block => block.Text).Should().Contain(["Proventos", "Líquido a pagar", "FGTS do mês"]);
            _context.Payroll.Detail!.CloseCommand.Execute(null);
            Render();

            await _context.MainWindow.NavigateAsync(PageKeys.Settings, "Configurações");
            Render();
            var tabs = Visible<TabControl>(window).Single();
            tabs.SelectedIndex = tabs.Items.OfType<TabItem>().ToList().FindIndex(tab => Equals(tab.Header, "Tabelas da folha"));
            Render();
            var settings = Visible<SettingsView>(window).Single();
            Visible<TextBlock>(settings).Select(block => block.Text).Should().Contain("Vigência: 01/2026 a 12/2026");
            Visible<IconButton>(settings).Select(button => button.Content).Should().Contain("Importar tabelas");
        }
        finally
        {
            Logger.Sink = previous;
        }

        sink.Errors.Should().BeEmpty();
    }
}
