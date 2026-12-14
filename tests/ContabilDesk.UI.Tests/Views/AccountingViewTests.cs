using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using ContabilDesk.Tests.Shared;
using ContabilDesk.UI.Controls;
using ContabilDesk.UI.ViewModels;
using ContabilDesk.UI.Views;
using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Tests.Views;

public sealed class AccountingViewTests : IDisposable
{
    private readonly TestContext _context = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-accview-{Guid.NewGuid():N}");

    public AccountingViewTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private async Task<MainWindow> ShowAsync(string page, string title, bool withStatement)
    {
        var company = await _context.AddCompanyAsync();
        var window = new MainWindow { DataContext = _context.MainWindow };
        window.Show();
        await _context.MainWindow.StartAsync();
        await _context.Selection.SelectCompanyAsync(company);

        if (withStatement)
        {
            await _context.Documents.ActivateAsync();
            var path = Path.Combine(_folder, "extrato.ofx");
            await File.WriteAllTextAsync(path, InvoiceSamples.Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL"), ("20261106", "50.00", "A2", "COISA")));
            await _context.Documents.AddFilesAsync([path]);
            _context.Documents.Deactivate();
        }

        await _context.MainWindow.NavigateAsync(page, title);
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static List<Notice> Notices<TView>(Window window) where TView : Control =>
        window.GetVisualDescendants().OfType<TView>().Single().GetVisualDescendants().OfType<Notice>().Where(notice => notice.IsEffectivelyVisible).ToList();

    [AvaloniaFact]
    public async Task StatementPage_IsSelectedInTheMenuAndShowsEmptyNotice()
    {
        var window = await ShowAsync(PageKeys.Statement, "Extrato bancário", withStatement: false);

        window.GetVisualDescendants().OfType<FANavigationView>().Single()
            .SelectedItem.Should().BeOfType<FANavigationViewItem>().Which.Tag.Should().Be(PageKeys.Statement);
        Notices<StatementView>(window).Should().ContainSingle().Which.Title.Should().Be("Nenhum movimento no extrato");
        window.GetVisualDescendants().OfType<StatementView>().Single().GetVisualDescendants().OfType<PageContainer>().Where(page => page.IsEffectivelyVisible).Should().ContainSingle();
    }

    [AvaloniaFact]
    public async Task StatementPage_ShowsTheTableAndAnIconButtonToReconcile()
    {
        var window = await ShowAsync(PageKeys.Statement, "Extrato bancário", withStatement: true);

        var view = window.GetVisualDescendants().OfType<StatementView>().Single();
        var grid = view.GetVisualDescendants().OfType<DataGrid>().Single();
        grid.IsEffectivelyVisible.Should().BeTrue();
        grid.Columns.Select(column => column.Header).Should().Equal("Ações", "Data", "Histórico", "Tipo", "Valor", "Classificação", "Conta", "Origem");
        var button = view.GetVisualDescendants().OfType<IconButton>().Single(button => button.Name?.StartsWith("PART_", StringComparison.Ordinal) != true);
        button.Content.Should().Be("Conciliar");
        button.GetVisualDescendants().OfType<FASymbolIcon>().Should().NotBeEmpty();
        button.IsEnabled.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task StatementPage_ReconcileButtonIsDisabledWithoutEntries()
    {
        var window = await ShowAsync(PageKeys.Statement, "Extrato bancário", withStatement: false);

        window.GetVisualDescendants().OfType<StatementView>().Single().GetVisualDescendants().OfType<IconButton>().Single(found => found.Name?.StartsWith("PART_", StringComparison.Ordinal) != true).IsEnabled.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task JournalPage_HasActionsFirstAndFrozenWithIconOnlyButtons()
    {
        var window = await ShowAsync(PageKeys.Journal, "Lançamentos", withStatement: true);
        await _context.Statement.ActivateAsync();
        await _context.Statement.ReconcileCommand.ExecuteAsync(null);
        _context.Statement.Deactivate();
        await _context.Journal.RefreshAsync();
        Dispatcher.UIThread.RunJobs();

        var grid = window.GetVisualDescendants().OfType<JournalView>().Single().GetVisualDescendants().OfType<DataGrid>().Single();
        grid.IsEffectivelyVisible.Should().BeTrue();
        grid.Columns.Select(column => column.Header).Should().Equal("Ações", "Data", "Débito", "Crédito", "Valor", "Histórico", "Situação");
        grid.FrozenColumnCount.Should().Be(1);
        var buttons = grid.GetVisualDescendants().OfType<IconOnlyButton>().Where(candidate => candidate.IsEffectivelyVisible).ToList();
        buttons.Select(button => button.Label).Should().Equal("Confirmar lançamento", "Editar lançamento");
        buttons.Select(button => ToolTip.GetTip(button)).Should().Equal("Confirmar lançamento", "Editar lançamento");
    }

    [AvaloniaFact]
    public async Task JournalPage_WithoutEntriesShowsEmptyNotice()
    {
        var window = await ShowAsync(PageKeys.Journal, "Lançamentos", withStatement: false);

        Notices<JournalView>(window).Should().ContainSingle().Which.Title.Should().Be("Nenhum lançamento sugerido");
    }
}
