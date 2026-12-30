using System.Text;
using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;
using ContabilDesk.UI.Controls;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Tests.ViewModels;

public sealed class DocumentsViewModelTests : IDisposable
{
    private static readonly string NfeXml = ContabilDesk.Tests.Shared.InvoiceSamples.Nfe();

    private readonly TestContext _context = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-ui-{Guid.NewGuid():N}");

    public DocumentsViewModelTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private DocumentsViewModel ViewModel => _context.Documents;

    private string Write(string name, string content)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, content, new UTF8Encoding(false));
        return path;
    }

    private async Task<Company> SelectCompanyAsync()
    {
        var company = await _context.AddCompanyAsync();
        await _context.Selection.InitializeAsync();
        await _context.Selection.SelectCompanyAsync(company);
        return company;
    }

    private async Task<DocumentsViewModel> OpenAsync()
    {
        await SelectCompanyAsync();
        await ViewModel.ActivateAsync();
        return ViewModel;
    }

    private async Task<IReadOnlyList<Notification>> NotificationsAsync() => await _context.NotificationRepository.ListAsync(200);

    [Fact]
    public async Task Page_IsTheCompetencePageAndNeedsSelection()
    {
        ViewModel.Title.Should().Be("Competência");
        ViewModel.RequiresSelection.Should().BeTrue();
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Activate_WithoutCompanyShowsTheSelectNoticeAndBlocksUpload()
    {
        await _context.Selection.InitializeAsync();

        await ViewModel.ActivateAsync();

        ViewModel.HasNoCompany.Should().BeTrue();
        ViewModel.CanAddFiles.Should().BeFalse();
        ViewModel.ShowEmptyNotice.Should().BeFalse();
        ViewModel.Subtitle.Should().BeEmpty();
        _context.PeriodRepository.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Activate_CreatesThePeriodOnFirstOpenAndShowsTheEmptyNotice()
    {
        var viewModel = await OpenAsync();

        viewModel.HasCompany.Should().BeTrue();
        viewModel.CanAddFiles.Should().BeTrue();
        viewModel.ShowEmptyNotice.Should().BeTrue();
        viewModel.ShowEmptyTrashNotice.Should().BeFalse();
        viewModel.Subtitle.Should().Be("Padaria Pão Quente Ltda · 11/2026");
        var period = _context.PeriodRepository.Stored.Should().ContainSingle().Subject;
        period.YearMonth.Should().Be(new YearMonth(2026, 11));
    }

    [Fact]
    public async Task Activate_OpeningAgainDoesNotCreateAnotherPeriod()
    {
        var viewModel = await OpenAsync();

        await viewModel.ActivateAsync();

        _context.PeriodRepository.Stored.Should().ContainSingle();
    }

    [Fact]
    public async Task AddFiles_ListsTheFilesAndPublishesOneSuccessNotification()
    {
        var viewModel = await OpenAsync();

        await viewModel.AddFilesAsync([Write("a.xml", NfeXml), Write("b.ofx", ContabilDesk.Tests.Shared.InvoiceSamples.Ofx(("20261105", "-10.00", "A1", "TARIFA")))]);

        viewModel.Rows.Select(row => row.Name).Should().Equal("b.ofx", "a.xml");
        viewModel.ShowEmptyNotice.Should().BeFalse();
        viewModel.HasRows.Should().BeTrue();
        var notification = (await NotificationsAsync()).Should().ContainSingle().Subject;
        notification.Kind.Should().Be(NotificationKind.Success);
        notification.Title.Should().Be("2 arquivos adicionados");
        notification.Message.Should().Be("Padaria Pão Quente Ltda · 11/2026");
        _context.Dialogs.Errors.Should().BeEmpty();
    }

    [Fact]
    public async Task AddFiles_SingleFileUsesTheSingularTitle()
    {
        var viewModel = await OpenAsync();

        await viewModel.AddFilesAsync([Write("a.xml", NfeXml)]);

        (await NotificationsAsync()).Single().Title.Should().Be("1 arquivo adicionado");
    }

    [Fact]
    public async Task AddFiles_DuplicateIsBlockedAndReportedAsAWarning()
    {
        var viewModel = await OpenAsync();
        var path = Write("a.xml", NfeXml);
        await viewModel.AddFilesAsync([path]);

        await viewModel.AddFilesAsync([path]);

        viewModel.Rows.Should().ContainSingle();
        var warning = (await NotificationsAsync()).Single(notification => notification.Kind == NotificationKind.Warning);
        warning.Title.Should().Be("1 arquivo precisa de atenção");
        warning.Message.Should().Be("a.xml: Este arquivo já foi enviado nesta competência.");
    }

    [Fact]
    public async Task AddFiles_UnrecognizedFileIsListedWithErrorStatusAndAlsoWarns()
    {
        var viewModel = await OpenAsync();

        await viewModel.AddFilesAsync([Write("dados.csv", "a;b")]);

        var row = viewModel.Rows.Should().ContainSingle().Subject;
        row.StatusText.Should().Be("Erro");
        row.StatusKind.Should().Be(NoticeKind.Error);
        row.Message.Should().Be("Tipo de arquivo não reconhecido.");
        row.KindText.Should().Be("Desconhecido");
        var notifications = await NotificationsAsync();
        notifications.Should().ContainSingle().Which.Kind.Should().Be(NotificationKind.Warning);
    }

    [Fact]
    public async Task AddFiles_ManyProblemsAreSummarizedInTheWarning()
    {
        var viewModel = await OpenAsync();
        var missing = Enumerable.Range(1, 5).Select(index => Path.Combine(_folder, $"sumiu{index}.xml")).ToList();

        await viewModel.AddFilesAsync(missing);

        var warning = (await NotificationsAsync()).Single();
        warning.Title.Should().Be("5 arquivos precisam de atenção");
        warning.Message.Split('\n').Should().HaveCount(4);
        warning.Message.Should().EndWith("e mais 2.");
        viewModel.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task AddFiles_MixedBatchPublishesSuccessAndWarning()
    {
        var viewModel = await OpenAsync();

        await viewModel.AddFilesAsync([Write("a.xml", NfeXml), Path.Combine(_folder, "sumiu.xml")]);

        (await NotificationsAsync()).Select(notification => notification.Kind)
            .Should().BeEquivalentTo([NotificationKind.Success, NotificationKind.Warning]);
    }

    [Theory]
    [InlineData(true, "Conferir", NoticeKind.Warning)]
    [InlineData(false, "Validado", NoticeKind.Success)]
    public void Row_ValidatedStatementShowsConferenceOnlyWhenFlagged(bool needsConference, string expectedText, NoticeKind expectedKind)
    {
        var document = new Document { Kind = DocumentKind.PdfStatement, Status = DocumentStatus.Validated, NeedsConference = needsConference };

        var row = new DocumentRowViewModel(document, _ => Task.CompletedTask, _ => Task.CompletedTask, _ => Task.CompletedTask, () => { });

        row.StatusText.Should().Be(expectedText);
        row.StatusKind.Should().Be(expectedKind);
    }

    [Fact]
    public async Task AddFiles_PdfShowsWarningStatusButCountsAsAdded()
    {
        var viewModel = await OpenAsync();

        await viewModel.AddFilesAsync([Write("holerite.pdf", "%PDF-1.7")]);

        var row = viewModel.Rows.Single();
        row.StatusText.Should().Be("Conferir");
        row.StatusKind.Should().Be(NoticeKind.Warning);
        row.KindText.Should().Be("Holerite em PDF");
        (await NotificationsAsync()).Should().ContainSingle().Which.Kind.Should().Be(NotificationKind.Success);
    }

    [Fact]
    public async Task AddFiles_FormatsSizeAndLocalTime()
    {
        var viewModel = await OpenAsync();

        await viewModel.AddFilesAsync([Write("a.xml", NfeXml)]);

        var row = viewModel.Rows.Single();
        row.UploadedText.Should().Be("11/12/2026 10:00");
        row.SizeText.Should().Be(DocumentRowViewModel.FormatSize(Encoding.UTF8.GetByteCount(NfeXml))).And.EndWith("KB");
    }

    [Theory]
    [InlineData(0L, "0 B")]
    [InlineData(1023L, "1023 B")]
    [InlineData(1024L, "1 KB")]
    [InlineData(1536L, "1,5 KB")]
    [InlineData(1048576L, "1 MB")]
    [InlineData(5452595L, "5,2 MB")]
    public void FormatSize_UsesBinaryUnitsWithCommaDecimal(long bytes, string expected)
    {
        DocumentRowViewModel.FormatSize(bytes).Should().Be(expected);
    }

    [Fact]
    public async Task AddFiles_WithoutCompanyOrWithEmptyListDoesNothing()
    {
        await _context.Selection.InitializeAsync();
        await ViewModel.ActivateAsync();

        await ViewModel.AddFilesAsync([Write("a.xml", NfeXml)]);
        await SelectCompanyAsync();
        await ViewModel.ActivateAsync();
        await ViewModel.AddFilesAsync([]);

        _context.DocumentRepository.Stored.Should().BeEmpty();
        (await NotificationsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task AddFiles_IsBlockedWhileTheTrashIsShown()
    {
        var viewModel = await OpenAsync();
        viewModel.ShowTrash = true;

        await viewModel.AddFilesAsync([Write("a.xml", NfeXml)]);

        viewModel.CanAddFiles.Should().BeFalse();
        _context.DocumentRepository.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task AddFiles_StorageFailureShowsErrorModalAndNoSuccessNotification()
    {
        var viewModel = await OpenAsync();
        _context.DocumentStorage.FailWith = new InvalidOperationException("disco quebrou");

        await viewModel.AddFilesAsync([Write("a.xml", NfeXml)]);

        _context.Dialogs.Errors.Should().ContainSingle();
        (await NotificationsAsync()).Where(notification => notification.Kind == NotificationKind.Success).Should().BeEmpty();
        viewModel.IsImporting.Should().BeFalse();
        viewModel.CanAddFiles.Should().BeTrue();
    }

    [Fact]
    public async Task SelectFiles_UsesThePickerAndImportsWhatWasChosen()
    {
        var viewModel = await OpenAsync();
        _context.FilePicker.Answer = [Write("a.xml", NfeXml)];

        await viewModel.SelectFilesCommand.ExecuteAsync(null);

        _context.FilePicker.Titles.Should().ContainSingle();
        viewModel.Rows.Should().ContainSingle();
    }

    [Fact]
    public async Task SelectFiles_CancelledPickerChangesNothing()
    {
        var viewModel = await OpenAsync();

        await viewModel.SelectFilesCommand.ExecuteAsync(null);

        viewModel.Rows.Should().BeEmpty();
        (await NotificationsAsync()).Should().BeEmpty();
        _context.Dialogs.Errors.Should().BeEmpty();
    }

    [Fact]
    public async Task SelectFiles_PickerFailureShowsErrorModal()
    {
        var viewModel = await OpenAsync();
        _context.FilePicker.FailWith = new InvalidOperationException("sem janela");

        await viewModel.SelectFilesCommand.ExecuteAsync(null);

        _context.Dialogs.Errors.Should().ContainSingle();
    }

    [Fact]
    public async Task DropFiles_ImportsThePaths()
    {
        var viewModel = await OpenAsync();

        await viewModel.DropFilesCommand.ExecuteAsync(new List<string> { Write("a.xml", NfeXml) });

        viewModel.Rows.Should().ContainSingle();
    }

    [Fact]
    public async Task Move_AsksForTheNewPeriodStartingAtThePreviousMonthAndCancelChangesNothing()
    {
        var viewModel = await OpenAsync();
        await viewModel.AddFilesAsync([Write("a.xml", NfeXml)]);
        _context.Dialogs.PeriodAnswer = null;

        await viewModel.Rows.Single().MoveCommand.ExecuteAsync(null);

        var request = _context.Dialogs.PeriodRequests.Should().ContainSingle().Subject;
        request.Title.Should().Be("Mover para outra competência");
        request.Message.Should().Contain("a.xml").And.Contain($"{_context.Selection.Period.Month:00}/{_context.Selection.Period.Year}");
        request.Initial.Should().Be(_context.Selection.Period.AddMonths(-1));
        viewModel.Rows.Should().ContainSingle();
        (await NotificationsAsync()).Should().NotContain(notification => notification.Title.Contains("movido de competência", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Move_ToAnotherPeriodRemovesTheRowNotifiesAndShowsItThere()
    {
        var viewModel = await OpenAsync();
        await viewModel.AddFilesAsync([Write("a.xml", NfeXml)]);
        var target = _context.Selection.Period.AddMonths(-1);
        _context.Dialogs.PeriodAnswer = target;

        await viewModel.Rows.Single().MoveCommand.ExecuteAsync(null);

        viewModel.Rows.Should().BeEmpty();
        viewModel.ShowEmptyNotice.Should().BeTrue();
        var notification = (await NotificationsAsync()).Should().ContainSingle(item => item.Title == "Arquivo movido de competência").Subject;
        notification.Kind.Should().Be(NotificationKind.Success);
        notification.Message.Should().StartWith($"a.xml agora está em {target.Month:00}/{target.Year}.");
        _context.Dialogs.Confirmations.Should().BeEmpty();

        await _context.Selection.SelectPeriodAsync(target);
        await viewModel.RefreshAsync();

        viewModel.Rows.Should().ContainSingle().Which.Name.Should().Be("a.xml");
    }

    [Fact]
    public async Task Move_ToTheSamePeriodWarnsAndKeepsTheRow()
    {
        var viewModel = await OpenAsync();
        await viewModel.AddFilesAsync([Write("a.xml", NfeXml)]);
        _context.Dialogs.PeriodAnswer = _context.Selection.Period;

        await viewModel.Rows.Single().MoveCommand.ExecuteAsync(null);

        viewModel.Rows.Should().ContainSingle();
        var notification = (await NotificationsAsync()).Should().ContainSingle(item => item.Title == "O arquivo não foi movido").Subject;
        notification.Kind.Should().Be(NotificationKind.Warning);
        notification.Message.Should().Be("a.xml: O arquivo já está nessa competência.");
    }

    [Fact]
    public async Task Move_ToAPeriodThatAlreadyHasTheFileWarnsAndKeepsTheRow()
    {
        var viewModel = await OpenAsync();
        var path = Write("a.xml", NfeXml);
        await viewModel.AddFilesAsync([path]);
        var target = _context.Selection.Period.AddMonths(-1);
        await _context.Selection.SelectPeriodAsync(target);
        await viewModel.RefreshAsync();
        await viewModel.AddFilesAsync([path]);
        await _context.Selection.SelectPeriodAsync(target.AddMonths(1));
        await viewModel.RefreshAsync();
        _context.Dialogs.PeriodAnswer = target;

        await viewModel.Rows.Single().MoveCommand.ExecuteAsync(null);

        viewModel.Rows.Should().ContainSingle();
        (await NotificationsAsync()).Should().Contain(item => item.Title == "O arquivo não foi movido" && item.Message.Contains("já existe na competência de destino", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Move_UnexpectedFailureShowsTheErrorModal()
    {
        var viewModel = await OpenAsync();
        await viewModel.AddFilesAsync([Write("a.xml", NfeXml)]);
        _context.Dialogs.PeriodAnswer = _context.Selection.Period.AddMonths(-1);
        _context.DocumentRepository.FailWith = new InvalidOperationException("banco");

        await viewModel.Rows.Single().MoveCommand.ExecuteAsync(null);

        _context.Dialogs.Errors.Should().Contain(error => error.Title == "Algo deu errado" && error.Message.Contains("mover o arquivo", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Trash_MovesTheRowToTheTrashAndNotifiesWithoutAskingConfirmation()
    {
        var viewModel = await OpenAsync();
        await viewModel.AddFilesAsync([Write("a.xml", NfeXml)]);

        await viewModel.Rows.Single().TrashCommand.ExecuteAsync(null);

        viewModel.Rows.Should().BeEmpty();
        viewModel.ShowEmptyNotice.Should().BeTrue();
        _context.Dialogs.Confirmations.Should().BeEmpty();
        (await NotificationsAsync()).Should().Contain(notification => notification.Title == "Arquivo movido para a lixeira" && notification.Message == "a.xml");

        viewModel.ShowTrash = true;
        await viewModel.RefreshAsync();

        var row = viewModel.Rows.Should().ContainSingle().Subject;
        row.IsTrashed.Should().BeTrue();
        row.StatusText.Should().Be("Na lixeira");
        viewModel.ShowEmptyTrashNotice.Should().BeFalse();
    }

    [Fact]
    public async Task Trash_EmptyTrashShowsItsOwnNotice()
    {
        var viewModel = await OpenAsync();

        viewModel.ShowTrash = true;
        await viewModel.RefreshAsync();

        viewModel.ShowEmptyTrashNotice.Should().BeTrue();
        viewModel.ShowEmptyNotice.Should().BeFalse();
    }

    [Fact]
    public async Task Restore_BringsTheFileBackWithItsPreviousStatus()
    {
        var viewModel = await OpenAsync();
        await viewModel.AddFilesAsync([Write("dados.csv", "a;b")]);
        await viewModel.Rows.Single().TrashCommand.ExecuteAsync(null);
        viewModel.ShowTrash = true;
        await viewModel.RefreshAsync();

        await viewModel.Rows.Single().RestoreCommand.ExecuteAsync(null);

        viewModel.Rows.Should().BeEmpty();
        viewModel.ShowTrash = false;
        await viewModel.RefreshAsync();
        viewModel.Rows.Single().StatusText.Should().Be("Erro");
        (await NotificationsAsync()).Should().Contain(notification => notification.Title == "Arquivo restaurado");
    }

    private async Task<DocumentsViewModel> OpenWithThreeAsync()
    {
        var viewModel = await OpenAsync();
        await viewModel.AddFilesAsync([Write("a.xml", ContabilDesk.Tests.Shared.InvoiceSamples.Nfe(number: 1)), Write("b.xml", ContabilDesk.Tests.Shared.InvoiceSamples.Nfe(number: 2)), Write("c.xml", ContabilDesk.Tests.Shared.InvoiceSamples.Nfe(number: 3))]);
        return viewModel;
    }

    [Fact]
    public async Task Selection_StartsEmptyAndFollowsTheCheckedRows()
    {
        var viewModel = await OpenWithThreeAsync();

        viewModel.HasSelection.Should().BeFalse();
        viewModel.SelectionText.Should().Be("0 arquivos selecionados");
        viewModel.CanTrashSelection.Should().BeFalse();

        viewModel.Rows[0].IsSelected = true;

        viewModel.SelectedCount.Should().Be(1);
        viewModel.SelectionText.Should().Be("1 arquivo selecionado");
        viewModel.CanTrashSelection.Should().BeTrue();
        viewModel.AllSelected.Should().BeFalse();

        viewModel.Rows[1].IsSelected = true;
        viewModel.Rows[2].IsSelected = true;

        viewModel.AllSelected.Should().BeTrue();
        viewModel.SelectionText.Should().Be("3 arquivos selecionados");
    }

    [Fact]
    public async Task Selection_SelectAllChecksEveryRowAndUnchecksThemAgain()
    {
        var viewModel = await OpenWithThreeAsync();

        viewModel.AllSelected = true;
        viewModel.Rows.Should().OnlyContain(row => row.IsSelected);
        viewModel.SelectedCount.Should().Be(3);

        viewModel.Rows[1].IsSelected = false;
        viewModel.AllSelected.Should().BeFalse();
        viewModel.SelectedCount.Should().Be(2);

        viewModel.AllSelected = true;
        viewModel.SelectedCount.Should().Be(3);

        viewModel.AllSelected = false;
        viewModel.Rows.Should().OnlyContain(row => !row.IsSelected);
        viewModel.HasSelection.Should().BeFalse();
    }

    [Fact]
    public async Task Selection_ClearCommandAndRefreshAndTrashToggleReset()
    {
        var viewModel = await OpenWithThreeAsync();
        viewModel.AllSelected = true;

        viewModel.ClearSelectionCommand.Execute(null);
        viewModel.HasSelection.Should().BeFalse();
        viewModel.AllSelected.Should().BeFalse();

        viewModel.Rows[0].IsSelected = true;
        viewModel.ShowTrash = true;
        await viewModel.RefreshAsync();
        viewModel.HasSelection.Should().BeFalse();
        viewModel.CanTrashSelection.Should().BeFalse();
        viewModel.CanRestoreSelection.Should().BeFalse();
    }

    [Fact]
    public async Task TrashSelected_SendsOnlyTheCheckedRowsAndPublishesOneNotification()
    {
        var viewModel = await OpenWithThreeAsync();
        viewModel.Rows.Single(row => row.Name == "a.xml").IsSelected = true;
        viewModel.Rows.Single(row => row.Name == "c.xml").IsSelected = true;

        await viewModel.TrashSelectedCommand.ExecuteAsync(null);

        viewModel.Rows.Should().ContainSingle().Which.Name.Should().Be("b.xml");
        viewModel.HasSelection.Should().BeFalse();
        _context.Dialogs.Confirmations.Should().BeEmpty();
        var notification = (await NotificationsAsync()).Should().ContainSingle(item => item.Title == "2 arquivos movidos para a lixeira").Subject;
        notification.Kind.Should().Be(NotificationKind.Success);

        viewModel.ShowTrash = true;
        await viewModel.RefreshAsync();
        viewModel.Rows.Select(row => row.Name).Should().BeEquivalentTo("a.xml", "c.xml");
    }

    [Fact]
    public async Task RestoreSelected_BringsBackOnlyTheCheckedRows()
    {
        var viewModel = await OpenWithThreeAsync();
        viewModel.AllSelected = true;
        await viewModel.TrashSelectedCommand.ExecuteAsync(null);
        viewModel.ShowTrash = true;
        await viewModel.RefreshAsync();
        viewModel.CanRestoreSelection.Should().BeFalse();
        viewModel.Rows.Single(row => row.Name == "b.xml").IsSelected = true;
        viewModel.CanRestoreSelection.Should().BeTrue();
        viewModel.CanTrashSelection.Should().BeFalse();

        await viewModel.RestoreSelectedCommand.ExecuteAsync(null);

        viewModel.Rows.Select(row => row.Name).Should().BeEquivalentTo("a.xml", "c.xml");
        (await NotificationsAsync()).Should().Contain(item => item.Title == "Arquivo restaurado" && item.Message == "b.xml");
    }

    [Fact]
    public async Task MoveSelected_AsksOnceAndMovesAllCheckedRows()
    {
        var viewModel = await OpenWithThreeAsync();
        var target = _context.Selection.Period.AddMonths(-1);
        _context.Dialogs.PeriodAnswer = target;
        viewModel.Rows.Single(row => row.Name == "a.xml").IsSelected = true;
        viewModel.Rows.Single(row => row.Name == "b.xml").IsSelected = true;

        await viewModel.MoveSelectedCommand.ExecuteAsync(null);

        _context.Dialogs.PeriodRequests.Should().ContainSingle().Which.Message.Should().Contain("os 2 arquivos selecionados").And.Contain("eles estão");
        viewModel.Rows.Should().ContainSingle().Which.Name.Should().Be("c.xml");
        var notification = (await NotificationsAsync()).Should().ContainSingle(item => item.Title == "2 arquivos movidos de competência").Subject;
        notification.Message.Should().StartWith($"Agora em {target.Month:00}/{target.Year}.");

        await _context.Selection.SelectPeriodAsync(target);
        await viewModel.RefreshAsync();
        viewModel.Rows.Select(row => row.Name).Should().BeEquivalentTo("a.xml", "b.xml");
    }

    [Fact]
    public async Task MoveSelected_ReportsWhichFilesWereRefusedAndStillMovesTheOthers()
    {
        var viewModel = await OpenWithThreeAsync();
        var target = _context.Selection.Period.AddMonths(-1);
        await _context.Selection.SelectPeriodAsync(target);
        await viewModel.RefreshAsync();
        await viewModel.AddFilesAsync([Write("copia.xml", ContabilDesk.Tests.Shared.InvoiceSamples.Nfe(number: 1))]);
        await _context.Selection.SelectPeriodAsync(target.AddMonths(1));
        await viewModel.RefreshAsync();
        _context.Dialogs.PeriodAnswer = target;
        viewModel.AllSelected = true;

        await viewModel.MoveSelectedCommand.ExecuteAsync(null);

        viewModel.Rows.Should().ContainSingle();
        var notifications = await NotificationsAsync();
        notifications.Should().Contain(item => item.Title == "2 arquivos movidos de competência");
        var warning = notifications.Should().ContainSingle(item => item.Title == "O arquivo não foi movido").Subject;
        warning.Kind.Should().Be(NotificationKind.Warning);
        warning.Message.Should().Contain("já existe na competência de destino");
    }

    [Fact]
    public async Task MoveSelected_CancelKeepsRowsAndSelection()
    {
        var viewModel = await OpenWithThreeAsync();
        _context.Dialogs.PeriodAnswer = null;
        viewModel.AllSelected = true;

        await viewModel.MoveSelectedCommand.ExecuteAsync(null);

        viewModel.Rows.Should().HaveCount(3);
        viewModel.SelectedCount.Should().Be(3);
    }

    [Fact]
    public async Task TrashSelected_WithNothingCheckedDoesNothing()
    {
        var viewModel = await OpenWithThreeAsync();

        await viewModel.TrashSelectedCommand.ExecuteAsync(null);
        await viewModel.MoveSelectedCommand.ExecuteAsync(null);

        viewModel.Rows.Should().HaveCount(3);
        _context.Dialogs.PeriodRequests.Should().BeEmpty();
    }

    [Fact]
    public async Task Trash_FailureShowsErrorModal()
    {
        var viewModel = await OpenAsync();
        await viewModel.AddFilesAsync([Write("a.xml", NfeXml)]);
        var row = viewModel.Rows.Single();
        _context.DocumentRepository.FailWith = new InvalidOperationException("banco");

        await row.TrashCommand.ExecuteAsync(null);

        _context.Dialogs.Errors.Should().ContainSingle();
    }

    [Fact]
    public async Task Activate_LoadFailureShowsErrorModalInsteadOfThrowing()
    {
        await SelectCompanyAsync();
        _context.PeriodRepository.FailWith = new InvalidOperationException("banco");

        await ViewModel.ActivateAsync();

        _context.Dialogs.Errors.Should().ContainSingle();
    }

    [Fact]
    public async Task SelectionChange_ReloadsTheListForTheNewPeriodWhileActive()
    {
        var viewModel = await OpenAsync();
        await viewModel.AddFilesAsync([Write("a.xml", NfeXml)]);

        await _context.Selection.SelectPeriodAsync(new YearMonth(2026, 10));
        await WaitRowsAsync(viewModel, 0);

        viewModel.Subtitle.Should().EndWith("10/2026");
        viewModel.ShowEmptyNotice.Should().BeTrue();

        await _context.Selection.SelectPeriodAsync(new YearMonth(2026, 11));
        await WaitRowsAsync(viewModel, 1);
    }

    [Fact]
    public async Task SelectionChange_IsIgnoredAfterLeavingThePage()
    {
        var viewModel = await OpenAsync();
        await viewModel.AddFilesAsync([Write("a.xml", NfeXml)]);

        viewModel.Deactivate();
        await _context.Selection.SelectPeriodAsync(new YearMonth(2026, 10));
        await Task.Delay(100, Xunit.TestContext.Current.CancellationToken);

        viewModel.Rows.Should().ContainSingle();
        _context.PeriodRepository.Stored.Should().ContainSingle();
    }

    [Fact]
    public async Task Navigation_LeavingAndComingBackKeepsASingleSubscription()
    {
        await SelectCompanyAsync();
        await _context.MainWindow.StartAsync();
        await _context.MainWindow.NavigateAsync(PageKeys.Period, "Competência");
        await _context.MainWindow.NavigateAsync(PageKeys.Companies, "Empresas");
        await _context.MainWindow.NavigateAsync(PageKeys.Period, "Competência");
        var before = _context.PeriodRepository.Stored.Count;

        await _context.Selection.SelectPeriodAsync(new YearMonth(2026, 9));
        await WaitRowsAsync(ViewModel, 0);

        _context.MainWindow.CurrentPage.Should().BeSameAs(ViewModel);
        _context.PeriodRepository.Stored.Count.Should().Be(before + 1);
    }

    private static async Task WaitRowsAsync(DocumentsViewModel viewModel, int count)
    {
        var deadline = DateTime.UtcNow.AddSeconds(3);

        while (viewModel.Rows.Count != count && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20, Xunit.TestContext.Current.CancellationToken);
        }

        viewModel.Rows.Should().HaveCount(count);
    }

    [Fact]
    public async Task Selection_CoversEveryPageAndIsClearedByTheSearch()
    {
        await OpenAsync();
        var paths = Enumerable.Range(1, 12).Select(number => Write($"arquivo-{number}.txt", $"conteudo {number}")).ToList();
        await ViewModel.AddFilesAsync(paths);

        ViewModel.AllSelected = true;
        ViewModel.Table.GoNextCommand.Execute(null);
        var selected = (ViewModel.SelectedCount, ViewModel.Rows.All(row => row.IsSelected), ViewModel.SelectAllText);
        ViewModel.Table.SearchText = "arquivo-1";
        var afterSearch = (ViewModel.SelectedCount, ViewModel.AllSelected, ViewModel.Table.TotalCount);
        ViewModel.Table.SearchText = string.Empty;

        selected.Should().Be((12, true, "Selecionar todos os 12"));
        afterSearch.Should().Be((0, false, 4));
        ViewModel.Table.Source.Should().OnlyContain(row => !row.IsSelected);
    }

    [Fact]
    public async Task Search_WithoutMatchExplainsInsteadOfSayingNothingWasSent()
    {
        await OpenAsync();
        await ViewModel.AddFilesAsync([Write("nota.txt", "x")]);

        ViewModel.Table.SearchText = "nada";

        ViewModel.ShowNoResultsNotice.Should().BeTrue();
        ViewModel.ShowEmptyNotice.Should().BeFalse();
        ViewModel.HasRows.Should().BeFalse();
    }

}
