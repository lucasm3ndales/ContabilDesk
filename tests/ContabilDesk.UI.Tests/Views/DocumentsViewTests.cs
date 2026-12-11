using Avalonia.Input.Raw;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using ContabilDesk.Core.Periods;
using ContabilDesk.UI.Controls;
using ContabilDesk.UI.ViewModels;
using ContabilDesk.UI.Views;
using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Tests.Views;

public sealed class DocumentsViewTests : IDisposable
{
    private static readonly string NfeXml = ContabilDesk.Tests.Shared.InvoiceSamples.Nfe();

    private readonly TestContext _context = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-view-{Guid.NewGuid():N}");

    public DocumentsViewTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private async Task<MainWindow> ShowAsync(bool withCompany = true)
    {
        if (withCompany)
        {
            await _context.AddCompanyAsync();
        }

        var window = new MainWindow { DataContext = _context.MainWindow };
        window.Show();
        await _context.MainWindow.StartAsync();

        if (withCompany)
        {
            await _context.Selection.SelectCompanyAsync((await _context.Repository.ListAsync()).First());
        }

        await _context.MainWindow.NavigateAsync(PageKeys.Period, "Competência");
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private string Write(string name, string content)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, content);
        return path;
    }

    private static List<T> Visible<T>(Window window) where T : Visual =>
        window.GetVisualDescendants().OfType<T>().Where(item => item.IsEffectivelyVisible).ToList();

    [AvaloniaFact]
    public async Task CompetenceMenuItemOpensTheDocumentsPageWithTheSelectionBar()
    {
        var window = await ShowAsync();

        window.GetVisualDescendants().OfType<DocumentsView>().Should().ContainSingle();
        window.GetVisualDescendants().OfType<SelectionBarView>().Single().IsEffectivelyVisible.Should().BeTrue();
        window.GetVisualDescendants().OfType<FANavigationView>().Single()
            .SelectedItem.Should().BeOfType<FANavigationViewItem>().Which.Tag.Should().Be(PageKeys.Period);
    }

    [AvaloniaFact]
    public async Task WithCompany_ShowsDropZoneAndEmptyNoticeInsideAPageContainer()
    {
        var window = await ShowAsync();

        var zone = Visible<FileDropZone>(window).Should().ContainSingle().Subject;
        zone.IsEnabled.Should().BeTrue();
        zone.GetVisualDescendants().OfType<IconButton>().Single().Content.Should().Be("Selecionar arquivos");
        Visible<Notice>(window).Where(notice => notice.GetVisualAncestors().OfType<DocumentsView>().Any())
            .Should().ContainSingle().Which.Title.Should().Be("Nenhum arquivo enviado");
        window.GetVisualDescendants().OfType<DocumentsView>().Single().GetVisualDescendants().OfType<PageContainer>().Should().ContainSingle();
    }

    [AvaloniaFact]
    public async Task WithoutCompany_ShowsInfoNoticeAndHidesTheDropZone()
    {
        var window = await ShowAsync(withCompany: false);

        Visible<FileDropZone>(window).Should().BeEmpty();
        var notice = Visible<Notice>(window).Single(candidate => candidate.GetVisualAncestors().OfType<DocumentsView>().Any());
        notice.Kind.Should().Be(NoticeKind.Info);
        notice.Title.Should().Be("Nenhuma empresa selecionada");
    }

    [AvaloniaFact]
    public async Task Table_HasActionsFirstAndFrozenWithIconOnlyButtonsAndTooltips()
    {
        var window = await ShowAsync();
        await _context.Documents.AddFilesAsync([Write("a.xml", NfeXml)]);
        Dispatcher.UIThread.RunJobs();

        var grid = window.GetVisualDescendants().OfType<DataGrid>().Single(candidate => candidate.IsEffectivelyVisible);
        grid.Columns.Select(column => column.Header).Should().Equal("Ações", "Arquivo", "Tipo", "Tamanho", "Enviado em", "Status", "Validação");
        grid.FrozenColumnCount.Should().Be(1);
        var buttons = grid.GetVisualDescendants().OfType<IconOnlyButton>().Where(button => button.IsEffectivelyVisible).ToList();
        buttons.Select(candidate => candidate.Label).Should().Equal("Mover para outra competência", "Mover para a lixeira");
        buttons.Should().OnlyContain(candidate => candidate.Content is FASymbolIcon);
        buttons.Select(candidate => ToolTip.GetTip(candidate)).Should().Equal("Mover para outra competência", "Mover para a lixeira");
    }

    [AvaloniaFact]
    public async Task BulkBar_AppearsWhenRowsAreCheckedWithIconButtonsAndSelectAll()
    {
        var window = await ShowAsync();
        await _context.Documents.AddFilesAsync([Write("a.xml", NfeXml), Write("b.xml", ContabilDesk.Tests.Shared.InvoiceSamples.Nfe(number: 2))]);
        Dispatcher.UIThread.RunJobs();
        var view = window.GetVisualDescendants().OfType<DocumentsView>().Single();
        var bulk = view.GetVisualDescendants().OfType<IconButton>().Where(button => button.IsEffectivelyVisible && button.Command == _context.Documents.TrashSelectedCommand);
        bulk.Should().BeEmpty();
        view.GetVisualDescendants().OfType<CheckBox>().Should().Contain(box => box.IsEffectivelyVisible && Equals(box.Content, "Selecionar todos"));

        _context.Documents.AllSelected = true;
        Dispatcher.UIThread.RunJobs();

        var buttons = view.GetVisualDescendants().OfType<IconButton>().Where(button => button.IsEffectivelyVisible).ToList();
        buttons.Select(button => button.Content).Should().Contain(["Mover para outra competência", "Mover para a lixeira", "Limpar seleção"]);
        buttons.Should().OnlyContain(button => button.GetVisualDescendants().OfType<FASymbolIcon>().Any());
        view.GetVisualDescendants().OfType<TextBlock>().Should().Contain(text => text.IsEffectivelyVisible && text.Text == "2 arquivos selecionados");
        var rowBoxes = view.GetVisualDescendants().OfType<DataGrid>().Single().GetVisualDescendants().OfType<CheckBox>().Where(box => box.IsEffectivelyVisible).ToList();
        rowBoxes.Should().HaveCount(2);
        rowBoxes.Should().OnlyContain(box => box.IsChecked == true);

        _context.Documents.ShowTrash = true;
        await _context.Documents.RefreshAsync();
        Dispatcher.UIThread.RunJobs();
        view.GetVisualDescendants().OfType<IconButton>().Where(button => button.IsEffectivelyVisible && Equals(button.Content, "Restaurar")).Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task ShowTrash_HidesTheDropZoneAndShowsRestoreInstead()
    {
        var window = await ShowAsync();
        await _context.Documents.AddFilesAsync([Write("a.xml", NfeXml)]);
        await _context.Documents.Rows.Single().TrashCommand.ExecuteAsync(null);

        _context.Documents.ShowTrash = true;
        await _context.Documents.RefreshAsync();
        Dispatcher.UIThread.RunJobs();

        window.GetVisualDescendants().OfType<FileDropZone>().Single().IsEnabled.Should().BeFalse();
        var grid = window.GetVisualDescendants().OfType<DataGrid>().Single(candidate => candidate.IsEffectivelyVisible);
        grid.GetVisualDescendants().OfType<IconOnlyButton>().Where(button => button.IsEffectivelyVisible)
            .Should().ContainSingle().Which.Label.Should().Be("Restaurar arquivo");
    }

    [AvaloniaFact]
    public async Task EmptyTrash_ShowsItsOwnNotice()
    {
        var window = await ShowAsync();

        _context.Documents.ShowTrash = true;
        await _context.Documents.RefreshAsync();
        Dispatcher.UIThread.RunJobs();

        Visible<Notice>(window).Where(notice => notice.GetVisualAncestors().OfType<DocumentsView>().Any())
            .Should().ContainSingle().Which.Title.Should().Be("A lixeira está vazia");
    }

    [AvaloniaFact]
    public async Task SelectButton_OpensThePickerAndImportsTheChosenFiles()
    {
        var window = await ShowAsync();
        _context.FilePicker.Answer = [Write("a.xml", NfeXml)];

        window.GetVisualDescendants().OfType<FileDropZone>().Single().GetVisualDescendants().OfType<IconButton>().Single().Command!.Execute(null);
        await WaitAsync(() => _context.Documents.Rows.Count == 1);

        _context.FilePicker.Titles.Should().ContainSingle();
    }

    [AvaloniaFact]
    public async Task DropZone_ExecutesTheDropCommandWithTheLocalPaths()
    {
        var window = await ShowAsync();
        var path = Write("a.xml", NfeXml);
        var file = await window.StorageProvider.TryGetFileFromPathAsync(new Uri(path));
        file.Should().NotBeNull();
        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.CreateFile(file!));
        var zone = window.GetVisualDescendants().OfType<FileDropZone>().Single();
        var center = zone.TranslatePoint(new Avalonia.Point(zone.Bounds.Width / 2, zone.Bounds.Height / 2), window)!.Value;

        window.DragDrop(center, RawDragEventType.DragEnter, transfer, DragDropEffects.Copy);
        zone.IsDragging.Should().BeTrue();
        window.DragDrop(center, RawDragEventType.Drop, transfer, DragDropEffects.Copy);
        zone.IsDragging.Should().BeFalse();
        await WaitAsync(() => _context.Documents.Rows.Count == 1);

        _context.Documents.Rows.Single().Name.Should().Be("a.xml");
    }

    [AvaloniaFact]
    public async Task DropZone_DraggingThingsThatAreNotFilesShowsNoHighlight()
    {
        var window = await ShowAsync();
        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.CreateText("texto solto"));
        var zone = window.GetVisualDescendants().OfType<FileDropZone>().Single();
        var center = zone.TranslatePoint(new Avalonia.Point(zone.Bounds.Width / 2, zone.Bounds.Height / 2), window)!.Value;

        window.DragDrop(center, RawDragEventType.DragEnter, transfer, DragDropEffects.Copy);
        window.DragDrop(center, RawDragEventType.Drop, transfer, DragDropEffects.Copy);

        zone.IsDragging.Should().BeFalse();
        _context.Documents.Rows.Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task ChangingThePeriodInTheBarReloadsTheOpenPage()
    {
        var window = await ShowAsync();
        await _context.Documents.AddFilesAsync([Write("a.xml", NfeXml)]);

        await _context.Selection.SelectPeriodAsync(new YearMonth(2026, 10));
        await WaitAsync(() => _context.Documents.Rows.Count == 0);
        Dispatcher.UIThread.RunJobs();

        Visible<Notice>(window).Should().Contain(notice => notice.Title == "Nenhum arquivo enviado");
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(3);

        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20, Xunit.TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
        }

        condition().Should().BeTrue();
    }
}
