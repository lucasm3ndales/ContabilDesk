using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Logging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using ContabilDesk.Tests.Shared;
using ContabilDesk.UI.Controls;
using ContabilDesk.UI.ViewModels;
using ContabilDesk.UI.Views;

namespace ContabilDesk.UI.Tests.Views;

public sealed class TableScreensTests : IDisposable
{
    private readonly TestContext _context = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-tables-{Guid.NewGuid():N}");

    public TableScreensTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static void Render()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static List<T> Visible<T>(Visual root) where T : Control =>
        root.GetVisualDescendants().OfType<T>().Where(control => control.IsEffectivelyVisible).ToList();

    private static string ValidCnpj(int number)
    {
        int[] weights = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
        var digits = $"{90000000 + number}0000";

        for (var round = 0; round < 2; round++)
        {
            var remainder = digits.Select((digit, index) => (digit - '0') * weights[weights.Length - digits.Length + index]).Sum() % 11;
            digits += remainder < 2 ? 0 : 11 - remainder;
        }

        return digits;
    }

    private async Task AddCompaniesAsync(int count)
    {
        foreach (var number in Enumerable.Range(1, count))
        {
            await _context.AddCompanyAsync(ValidCnpj(number), $"Empresa {number}");
        }
    }

    private async Task<MainWindow> OpenAsync()
    {
        var window = new MainWindow { DataContext = _context.MainWindow };
        window.Show();
        await _context.MainWindow.StartAsync();
        Render();
        return window;
    }

    private async Task FillPeriodAsync(bool withUnknownMovement = false)
    {
        var company = await _context.AddCompanyAsync();
        await _context.Selection.InitializeAsync();
        await _context.Selection.SelectCompanyAsync(company);
        await _context.Documents.ActivateAsync();
        var statement = Path.Combine(_folder, "extrato.ofx");
        await File.WriteAllTextAsync(statement, InvoiceSamples.Ofx(Enumerable.Range(1, 12)
            .Select(number => ("202611" + number.ToString("00"), $"-{number}.00", $"F{number}", $"TARIFA {number}"))
            .Concat(withUnknownMovement ? [("20261120", "-90.00", "F99", "COMPRA AVULSA")] : Array.Empty<(string, string, string, string)>())
            .ToArray()));
        var invoice = Path.Combine(_folder, "nota.xml");
        await File.WriteAllTextAsync(invoice, InvoiceSamples.Nfe());
        await _context.Documents.AddFilesAsync([statement, invoice]);
        await _context.Statement.ActivateAsync();
        await _context.Statement.ReconcileCommand.ExecuteAsync(null);
        _context.Documents.Deactivate();
        _context.Statement.Deactivate();
    }

    private static void Click(Window window, Control control)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Render();
    }

    private static DataGridColumnHeader Header(Window window, string title) =>
        Visible<DataGridColumnHeader>(window).Single(header => Equals(header.Content, title));

    private static void AssertTableStandard(Visual view)
    {
        var grids = Visible<DataGrid>(view);
        grids.Should().ContainSingle($"the screen {view.GetType().Name} must show its table");
        var grid = grids[0];
        var table = TableSort.GetTable(grid)!;
        var toolbar = Visible<TableToolbar>(view).Single();
        var pager = Visible<TablePager>(view).Single();

        toolbar.Table.Should().BeSameAs(table);
        pager.Table.Should().BeSameAs(table);
        var search = Visible<TextBox>(toolbar).Single(box => box.Name == "PART_Search");
        search.PlaceholderText.Should().StartWith("Buscar");
        search.TranslatePoint(default, view)!.Value.X.Should().BeLessThan(1 + toolbar.TranslatePoint(default, view)!.Value.X);
        pager.TranslatePoint(default, view)!.Value.Y.Should().BeLessThan(grid.TranslatePoint(default, view)!.Value.Y);

        var clear = Visible<IconButton>(toolbar).Single(button => Equals(button.Content, "Limpar filtros"));
        clear.IsEffectivelyEnabled.Should().BeFalse($"there is nothing to clear yet in {view.GetType().Name}");
        var unsort = Visible<IconButton>(toolbar).Single(button => Equals(button.Content, "Limpar ordenação"));
        unsort.IsEffectivelyEnabled.Should().BeFalse($"nothing is sorted yet in {view.GetType().Name}");
        var dates = Visible<DatePickerBox>(toolbar);
        var hasDates = view is DocumentsView or InvoicesView or StatementView or JournalView or HistoryView;
        dates.Should().HaveCount(hasDates ? 2 : 0, $"the screen {view.GetType().Name} filters by date only when its rows have one");
        dates.Should().OnlyContain(picker => picker.TranslatePoint(default, view)!.Value.Y >= search.TranslatePoint(default, view)!.Value.Y);

        grid.Columns.Sum(column => column.ActualWidth).Should().BeLessThanOrEqualTo(
            grid.Bounds.Width + 1,
            $"every column of {view.GetType().Name} fits the default window");

        foreach (var column in grid.Columns.Where(column => column.Header is not ("Ações" or "Validação")))
        {
            table.CanSort(column.SortMemberPath).Should().BeTrue($"the column {column.Header} must be sortable");
        }
    }

    [AvaloniaFact]
    public async Task EveryListScreen_HasSearchFirstPagerAboveAndSortableColumns()
    {
        await FillPeriodAsync(withUnknownMovement: true);
        var window = await OpenAsync();
        AssertTableStandard(Visible<CompaniesView>(window).Single());

        await _context.MainWindow.NavigateAsync(PageKeys.Period, "Competência");
        Render();
        AssertTableStandard(Visible<DocumentsView>(window).Single());
        await _context.MainWindow.NavigateAsync(PageKeys.Invoices, "Notas fiscais");
        Render();
        AssertTableStandard(Visible<InvoicesView>(window).Single());
        await _context.MainWindow.NavigateAsync(PageKeys.Statement, "Extrato bancário");
        Render();
        AssertTableStandard(Visible<StatementView>(window).Single());
        await _context.MainWindow.NavigateAsync(PageKeys.Journal, "Lançamentos");
        Render();
        AssertTableStandard(Visible<JournalView>(window).Single());
        await _context.MainWindow.NavigateAsync(PageKeys.Issues, "Pendências");
        Render();
        AssertTableStandard(Visible<IssuesView>(window).Single());
        await _context.MainWindow.NavigateAsync(PageKeys.Obligations, "Obrigações");
        Render();
        AssertTableStandard(Visible<ObligationsView>(window).Single());
        await _context.MainWindow.NavigateAsync(PageKeys.History, "Histórico e lixeira");
        Render();
        AssertTableStandard(Visible<HistoryView>(window).Single());
        await _context.Documents.ActivateAsync();
        await _context.Documents.Rows[0].TrashCommand.ExecuteAsync(null);
        _context.Documents.Deactivate();
        await _context.HistoryPage.RefreshAsync();
        Visible<TabControl>(window).Single().SelectedIndex = 1;
        Render();
        AssertTableStandard(Visible<HistoryView>(window).Single());

        await _context.MainWindow.NavigateAsync(PageKeys.Settings, "Configurações");
        Render();

        foreach (var index in new[] { 1, 2 })
        {
            Visible<TabControl>(window).Single().SelectedIndex = index;
            Render();
            AssertTableStandard(Visible<SettingsView>(window).Single());
        }
    }

    private static IconButton ClearButton(Window window) =>
        Visible<IconButton>(window).Single(button => Equals(button.Content, "Limpar filtros"));

    private static TextBox Input(DatePickerBox picker) => Visible<TextBox>(picker).Single();

    private static void Type(Window window, DatePickerBox picker, string text)
    {
        var input = Input(picker);
        input.Focus();
        input.Text = text;
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Render();
    }

    [AvaloniaFact]
    public async Task DateFields_FilterByTypedPeriodAndSurviveNavigation()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("pt-BR");
        var sink = new CapturingSink();
        var previous = Logger.Sink;
        Logger.Sink = sink;

        try
        {
            await FillPeriodAsync();
            var window = await OpenAsync();
            await _context.MainWindow.NavigateAsync(PageKeys.Statement, "Extrato bancário");
            Render();
            var table = _context.Statement.Table;
            var pickers = Visible<DatePickerBox>(window);
            pickers.Select(picker => Input(picker).PlaceholderText).Should().Equal("Data inicial", "Data final");

            Type(window, pickers[0], "03112026");
            Input(pickers[0]).Text.Should().Be("03/11/2026");
            Type(window, pickers[1], "05/11/2026");
            table.TotalCount.Should().Be(3);
            Type(window, pickers[1], "31/02/2026");
            var rejected = table.DateError;
            Type(window, pickers[1], "01/11/2026");
            var reversed = (table.DateError, table.TotalCount);

            await _context.MainWindow.NavigateAsync(PageKeys.Companies, "Empresas");
            Render();
            await _context.MainWindow.NavigateAsync(PageKeys.Statement, "Extrato bancário");
            Render();
            var kept = (table.StartDate, table.EndDate);
            var again = Visible<DatePickerBox>(window)[0];
            again.SelectedDate.Should().Be(new DateTime(2026, 11, 3));
            Click(window, ClearButton(window));

            rejected.Should().Be("Data inválida. Use dia/mês/ano.");
            reversed.Should().Be(("A data final é anterior à inicial.", 0));
            kept.Should().Be((new DateTime(2026, 11, 3), new DateTime(2026, 11, 1)));
            table.TotalCount.Should().Be(12);
            again.SelectedDate.Should().BeNull();
            table.DateError.Should().BeNull();
        }
        finally
        {
            Logger.Sink = previous;
            CultureInfo.CurrentCulture = culture;
        }

        sink.Errors.Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task ClearFilters_ResetsSearchPeriodAndScreenOptions()
    {
        await FillPeriodAsync();
        var window = await OpenAsync();
        await _context.MainWindow.NavigateAsync(PageKeys.Statement, "Extrato bancário");
        Render();
        var table = _context.Statement.Table;
        var option = Visible<CheckBox>(window).Single(box => Equals(box.Content, "Somente sem classificação"));
        ClearButton(window).IsEffectivelyEnabled.Should().BeFalse();

        option.IsChecked = true;
        Render();
        ClearButton(window).IsEffectivelyEnabled.Should().BeTrue();
        table.SearchText = "nada";
        table.StartDate = new DateTime(2026, 11, 3);
        Render();
        Click(window, ClearButton(window));

        option.IsChecked.Should().BeFalse();
        table.SearchText.Should().BeEmpty();
        table.StartDate.Should().BeNull();
        table.TotalCount.Should().Be(12);
        ClearButton(window).IsEffectivelyEnabled.Should().BeFalse();
    }

    private static void AssertFormReady(Window window)
    {
        Visible<FormField>(window).Should().NotBeEmpty();
        Visible<IconButton>(window).Select(button => button.Content as string).Should().Contain("Salvar").And.Contain(text => text!.StartsWith("Voltar para "));
        Visible<DataGrid>(window).Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task ManualWorkScreens_OpenAndCloseWithoutBindingErrors()
    {
        var sink = new CapturingSink();
        var previous = Logger.Sink;
        Logger.Sink = sink;

        try
        {
            await FillPeriodAsync(withUnknownMovement: true);
            var window = await OpenAsync();

            await _context.MainWindow.NavigateAsync(PageKeys.Statement, "Extrato bancário");
            Render();
            await _context.Statement.Rows[0].ClassifyCommand.ExecuteAsync(null);
            Render();
            AssertFormReady(window);
            await _context.Statement.BackCommand.ExecuteAsync(null);
            Render();

            await _context.MainWindow.NavigateAsync(PageKeys.Journal, "Lançamentos");
            Render();
            await _context.Journal.Rows[0].EditCommand.ExecuteAsync(null);
            Render();
            AssertFormReady(window);
            Visible<SearchSelect>(window).Where(box => box.ItemsSource == _context.Journal.Form!.Accounts).Should().OnlyContain(box => box.SelectedItem != null).And.HaveCount(2);
            await _context.Journal.BackCommand.ExecuteAsync(null);
            Render();

            await _context.MainWindow.NavigateAsync(PageKeys.Issues, "Pendências");
            Render();
            var revised = Visible<CheckBox>(Visible<DataGrid>(window).Single()).First();
            var reviewedRow = _context.Issues.Rows[0];
            Click(window, revised);
            _context.Issues.Rows[0].Should().BeSameAs(reviewedRow);
            reviewedRow.IsReviewed.Should().BeTrue();
            revised.IsChecked.Should().BeTrue();
            _context.Issues.Rows[0].OpenCommand.Execute(null);
            Render();
            AssertFormReady(window);
            await _context.Issues.BackCommand.ExecuteAsync(null);
            Render();

            await _context.MainWindow.NavigateAsync(PageKeys.Invoices, "Notas fiscais");
            Render();
            _context.Invoices.Rows[0].OpenCommand.Execute(null);
            Render();
            var detail = Visible<InvoicesView>(window).Single();
            var grid = Visible<DataGrid>(detail).Single();
            var table = TableSort.GetTable(grid)!;
            Visible<TablePager>(detail).Single().Table.Should().BeSameAs(table);
            grid.Columns.Should().OnlyContain(column => table.CanSort(column.SortMemberPath));
            grid.Columns.Sum(column => column.ActualWidth).Should().BeLessThanOrEqualTo(grid.Bounds.Width + 1);
            _context.Invoices.Detail!.CloseCommand.Execute(null);
            Render();

            await _context.MainWindow.NavigateAsync(PageKeys.Companies, "Empresas");
            Render();
        }
        finally
        {
            Logger.Sink = previous;
        }

        sink.Errors.Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task Calendar_OpensOnTheMonthOfTheListedRows()
    {
        await FillPeriodAsync();
        var window = await OpenAsync();
        await _context.MainWindow.NavigateAsync(PageKeys.Journal, "Lançamentos");
        Render();
        var picker = Visible<DatePickerBox>(window)[0];

        picker.IsDropDownOpen = true;
        Render();

        picker.DisplayDate.Should().BeSameDateAs(_context.Journal.Table.SuggestedDate!.Value);
        picker.DisplayDate.Month.Should().Be(11);
    }

    [AvaloniaFact]
    public async Task SmallestWindow_KeepsTheTableAndThePagerReachable()
    {
        await FillPeriodAsync();
        var window = await OpenAsync();
        window.Width = 800;
        window.Height = 500;
        Render();

        foreach (var (page, title) in new[] { (PageKeys.Companies, "Empresas"), (PageKeys.Period, "Competência"), (PageKeys.Statement, "Extrato bancário"), (PageKeys.Journal, "Lançamentos") })
        {
            await _context.MainWindow.NavigateAsync(page, title);
            Render();

            var grid = Visible<DataGrid>(window).Single();
            grid.Bounds.Height.Should().BeGreaterThanOrEqualTo(120, $"the table of {title} must stay usable");

            foreach (var button in Visible<IconOnlyButton>(Visible<TablePager>(window).Single()))
            {
                var right = button.TranslatePoint(new Point(button.Bounds.Width, 0), window)!.Value.X;
                right.Should().BeLessThanOrEqualTo(window.Bounds.Width, $"{button.Label} of {title} must be inside the window");
            }
        }
    }

    [AvaloniaFact]
    public async Task HeaderClick_SortsEveryPageAndMarksTheColumn()
    {
        await AddCompaniesAsync(12);
        var window = await OpenAsync();

        Click(window, Header(window, "Razão social"));
        var ascending = _context.Companies.Rows.Select(row => row.LegalName).ToList();
        var ascendingClasses = Header(window, "Razão social").Classes.ToList();
        Click(window, Header(window, "Razão social"));
        var descending = _context.Companies.Rows.Select(row => row.LegalName).ToList();

        ascending.Should().HaveCount(10).And.StartWith(["Empresa 1", "Empresa 2", "Empresa 3"]);
        ascendingClasses.Should().Contain(TableSort.AscendingClass);
        descending.Should().StartWith(["Empresa 12", "Empresa 11", "Empresa 10"]);
        var header = Header(window, "Razão social");
        header.Classes.Should().Contain(TableSort.DescendingClass).And.NotContain(TableSort.AscendingClass);
        var icon = header.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single(path => path.Name == "SortIcon");
        icon.IsVisible.Should().BeTrue();
        icon.Data.Should().NotBeNull();

        Click(window, Visible<IconButton>(window).Single(button => Equals(button.Content, "Limpar ordenação")));

        _context.Companies.Rows.Select(row => row.LegalName).Should().Equal(ascending);
        Header(window, "Razão social").Classes.Should().NotContain(TableSort.AscendingClass).And.NotContain(TableSort.DescendingClass);
    }

    [AvaloniaFact]
    public async Task PagerButtonsAndPageSize_ChangeTheRowsWithoutBindingErrors()
    {
        var sink = new CapturingSink();
        var previous = Logger.Sink;
        Logger.Sink = sink;

        try
        {
            await AddCompaniesAsync(12);
            var window = await OpenAsync();
            var pager = Visible<TablePager>(window).Single();
            var buttons = Visible<IconOnlyButton>(pager);

            Click(window, buttons.Single(button => button.Label == "Próxima página"));
            _context.Companies.Rows.Should().HaveCount(2);
            Visible<TextBlock>(pager).Select(text => text.Text).Should().Contain(["11–12 de 12", "Página 2 de 2"]);
            Visible<ComboBox>(pager).Single().SelectedItem = 25;
            Render();
            _context.Companies.Rows.Should().HaveCount(12);

            Visible<TextBox>(Visible<TableToolbar>(window).Single()).Single().Text = "sem resultado";
            Render();
            _context.Companies.ShowNoResultsNotice.Should().BeTrue();
            Visible<IconOnlyButton>(pager).Should().BeEmpty();

            await _context.MainWindow.NavigateAsync(PageKeys.Period, "Competência");
            Render();
            await _context.MainWindow.NavigateAsync(PageKeys.Companies, "Empresas");
            Render();
        }
        finally
        {
            Logger.Sink = previous;
        }

        sink.Errors.Should().BeEmpty();
    }

    private sealed class CapturingSink : ILogSink
    {
        public List<string> Errors { get; } = [];

        public bool IsEnabled(LogEventLevel level, string area) => area == LogArea.Binding && level >= LogEventLevel.Warning;

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate) => Errors.Add(messageTemplate);

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues) =>
            Errors.Add(messageTemplate + " | " + string.Join(" | ", propertyValues.Select(value => value?.ToString())));
    }
}
