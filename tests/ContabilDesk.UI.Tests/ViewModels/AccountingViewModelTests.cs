using AwesomeAssertions;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;
using ContabilDesk.Tests.Shared;
using ContabilDesk.UI.Controls;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Tests.ViewModels;

public sealed class AccountingViewModelTests : IDisposable
{
    private readonly TestContext _context = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-acc-{Guid.NewGuid():N}");
    private int _counter;

    public AccountingViewModelTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private StatementViewModel Statement => _context.Statement;

    private JournalViewModel Journal => _context.Journal;

    private async Task OpenAsync(params string[] files)
    {
        var company = await _context.AddCompanyAsync();
        await _context.Selection.InitializeAsync();
        await _context.Selection.SelectCompanyAsync(company);
        await _context.Documents.ActivateAsync();
        await _context.Documents.AddFilesAsync(files.Select(content =>
        {
            var path = Path.Combine(_folder, $"arquivo{++_counter}.{(content.StartsWith("OFX", StringComparison.Ordinal) ? "ofx" : "xml")}");
            File.WriteAllText(path, content);
            return path;
        }).ToList());
        await Statement.ActivateAsync();
        await Journal.ActivateAsync();
    }

    private static string Ofx(params (string Date, string Amount, string Id, string Memo)[] entries) => InvoiceSamples.Ofx(entries);

    [Fact]
    public void Pages_HaveTheirTitlesAndNeedSelection()
    {
        Statement.Title.Should().Be("Extrato bancário");
        Journal.Title.Should().Be("Lançamentos");
        Statement.RequiresSelection.Should().BeTrue();
        Journal.RequiresSelection.Should().BeTrue();
    }

    [Fact]
    public async Task WithoutCompany_BothPagesShowOnlyTheSelectNotice()
    {
        await _context.Selection.InitializeAsync();

        await Statement.ActivateAsync();
        await Journal.ActivateAsync();

        Statement.HasNoCompany.Should().BeTrue();
        Statement.ShowEmptyNotice.Should().BeFalse();
        Statement.CanReconcile.Should().BeFalse();
        Journal.HasNoCompany.Should().BeTrue();
        Journal.ShowEmptyNotice.Should().BeFalse();
    }

    [Fact]
    public async Task WithoutEntries_ShowEmptyNoticesAndBlockReconcile()
    {
        await OpenAsync();

        Statement.ShowEmptyNotice.Should().BeTrue();
        Statement.CanReconcile.Should().BeFalse();
        Journal.ShowEmptyNotice.Should().BeTrue();
        Statement.Summary.Should().BeEmpty();
    }

    [Fact]
    public async Task Statement_ListsEntriesWithFormattedValuesAndPendingClassification()
    {
        await OpenAsync(Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL"), ("20261106", "1500.50", "A2", "TED MISTERIOSA")));

        Statement.Rows.Should().HaveCount(2);
        var debit = Statement.Rows.Single(row => row.Description.StartsWith("TARIFA", StringComparison.Ordinal));
        debit.DateText.Should().Be("05/11/2026");
        debit.KindText.Should().Be("Débito");
        debit.AmountText.Should().Be("- R$ 12,00");
        debit.SourceText.Should().Be("OFX");
        debit.IsClassified.Should().BeFalse();
        debit.CategoryText.Should().Be("Ainda não conciliado");
        Statement.Rows.Single(row => row.KindText == "Crédito").AmountText.Should().Be("R$ 1.500,50");
        Statement.Summary.Should().Be("2 movimento(s) · Créditos R$ 1.500,50 · Débitos R$ 12,00 · 2 sem classificação");
        Statement.CanReconcile.Should().BeTrue();
    }

    [Fact]
    public async Task Reconcile_ClassifiesNotifiesAndRefreshesBothPages()
    {
        await OpenAsync(
            InvoiceSamples.Nfe(number: 5, total: "300.00"),
            Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL"), ("20261106", "300.00", "A2", "PIX RECEBIDO"), ("20261107", "-9.99", "A3", "COISA ESTRANHA")));

        await Statement.ReconcileCommand.ExecuteAsync(null);

        Statement.Rows.Single(row => row.Description == "PIX RECEBIDO").CategoryText.Should().Be("Recebimento de cliente");
        Statement.Rows.Single(row => row.Description == "TARIFA MENSAL").CategoryText.Should().Be("TARIFA");
        var pending = Statement.Rows.Single(row => row.Description == "COISA ESTRANHA");
        pending.IsClassified.Should().BeFalse();
        pending.ClassificationKind.Should().Be(NoticeKind.Warning);
        pending.CategoryText.Should().Be(ReconciliationService.UnclassifiedLabel);
        var notification = (await _context.NotificationRepository.ListAsync(200)).Single(item => item.Title == "Conciliação concluída");
        notification.Kind.Should().Be(NotificationKind.Warning);
        notification.Message.Should().Be("3 movimento(s): 1 recebimento(s), 0 pagamento(s), 1 por regra, 1 sem classificação. 2 lançamento(s) sugerido(s).");
        await Journal.RefreshAsync();
        Journal.Rows.Should().HaveCount(2);
        _context.Dialogs.Errors.Should().BeEmpty();
    }

    [Fact]
    public async Task Reconcile_EverythingClassifiedPublishesSuccess()
    {
        await OpenAsync(Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL")));

        await Statement.ReconcileCommand.ExecuteAsync(null);

        (await _context.NotificationRepository.ListAsync(200)).Single(item => item.Title == "Conciliação concluída").Kind.Should().Be(NotificationKind.Success);
    }

    [Fact]
    public async Task Reconcile_InvalidTablesShowAModalWithTheReasonAndNoSuccessNotification()
    {
        await OpenAsync(Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL")));
        _context.AccountingTables.FailWith = new AccountingTablesException("classification-rules.json: arquivo inválido.");

        await Statement.ReconcileCommand.ExecuteAsync(null);

        var error = _context.Dialogs.Errors.Should().ContainSingle().Subject;
        error.Title.Should().Be("Revise as configurações");
        error.Message.Should().Contain("classification-rules.json");
        (await _context.NotificationRepository.ListAsync(200)).Should().NotContain(item => item.Title == "Conciliação concluída");
        Statement.IsRunning.Should().BeFalse();
    }

    [Fact]
    public async Task Reconcile_UnexpectedFailureShowsGenericModal()
    {
        await OpenAsync(Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL")));
        _context.AccountingTables.FailWith = new InvalidOperationException("boom");

        await Statement.ReconcileCommand.ExecuteAsync(null);

        _context.Dialogs.Errors.Should().ContainSingle().Which.Title.Should().Be("Algo deu errado");
    }

    [Fact]
    public async Task Filter_OnlyUnclassifiedHidesTheRest()
    {
        await OpenAsync(Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL"), ("20261107", "-9.99", "A3", "COISA ESTRANHA")));
        await Statement.ReconcileCommand.ExecuteAsync(null);

        Statement.OnlyUnclassified = true;
        await Statement.RefreshAsync();

        Statement.Rows.Should().ContainSingle().Which.Description.Should().Be("COISA ESTRANHA");
        Statement.OnlyUnclassified = false;
    }

    [Fact]
    public async Task Search_FiltersStatementAndJournalByTextAndValueWithoutChangingTheSummary()
    {
        await OpenAsync(Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL"), ("20261107", "-1500.00", "A3", "ALUGUEL")));
        await Statement.ReconcileCommand.ExecuteAsync(null);
        await Journal.RefreshAsync();
        var summary = Statement.Summary;

        Statement.Table.SearchText = "tarifa";
        var byText = Statement.Rows.Select(row => row.Description).ToList();
        Statement.Table.SearchText = "1500";
        var byValue = Statement.Rows.Select(row => row.Description).ToList();
        Statement.Table.SearchText = "nada";
        Journal.Table.SearchText = "nada";
        var statementMatches = (Statement.ShowNoMatchesNotice, Statement.ShowNoResultsNotice, Statement.ShowEmptyNotice);
        var journalMatches = (Journal.ShowNoMatchesNotice, Journal.ShowNoResultsNotice, Journal.ShowEmptyNotice);

        byText.Should().Equal("TARIFA MENSAL");
        byValue.Should().Equal("ALUGUEL");
        statementMatches.Should().Be((true, false, false));
        journalMatches.Should().Be((true, false, false));
        Statement.Summary.Should().Be(summary);
        Statement.Table.SearchText = string.Empty;
        Journal.Table.SearchText = string.Empty;
    }

    [Fact]
    public async Task Period_FiltersByDateAndIsForgottenWithAnotherMonth()
    {
        await OpenAsync(Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL"), ("20261120", "-9.00", "A3", "ALUGUEL")));
        await Statement.ReconcileCommand.ExecuteAsync(null);
        await Journal.RefreshAsync();

        Statement.Table.StartDate = new DateTime(2026, 11, 10);
        Journal.Table.EndDate = new DateTime(2026, 11, 10);
        var statement = Statement.Rows.Select(row => row.Description).ToList();
        var journal = Journal.Rows.Count;
        await _context.Selection.SelectPeriodAsync(new YearMonth(2026, 10));
        await _context.Selection.SelectPeriodAsync(new YearMonth(2026, 11));
        await Statement.RefreshAsync();
        await Journal.RefreshAsync();

        statement.Should().Equal("ALUGUEL");
        journal.Should().Be(1);
        Statement.Table.HasDates.Should().BeFalse();
        Journal.Table.HasDates.Should().BeFalse();
        Statement.Rows.Should().HaveCount(2);
    }

    [Fact]
    public async Task Filter_OnlyUnclassifiedWithNothingPendingShowsTheSuccessNotice()
    {
        await OpenAsync(Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL")));
        await Statement.ReconcileCommand.ExecuteAsync(null);

        Statement.OnlyUnclassified = true;
        await Statement.RefreshAsync();

        Statement.Rows.Should().BeEmpty();
        Statement.ShowNoResultsNotice.Should().BeTrue();
        Statement.ShowEmptyNotice.Should().BeFalse();
    }

    [Fact]
    public async Task PdfEntries_ShowTheOriginAndUncertainSign()
    {
        await OpenAsync();
        var path = Path.Combine(_folder, "extrato.pdf");
        var builder = new UglyToad.PdfPig.Writer.PdfDocumentBuilder();
        var font = builder.AddStandard14Font(UglyToad.PdfPig.Fonts.Standard14Fonts.Standard14Font.Helvetica);
        builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4).AddText("05/11/2026 DEPOSITO EM CONTA 100,00", 10, new UglyToad.PdfPig.Core.PdfPoint(40, 780), font);
        await File.WriteAllBytesAsync(path, builder.Build(), Xunit.TestContext.Current.CancellationToken);
        await _context.Documents.AddFilesAsync([path]);

        await Statement.RefreshAsync();

        var row = Statement.Rows.Should().ContainSingle().Subject;
        row.SourceText.Should().Be("PDF, conferir");
        row.IsUncertain.Should().BeTrue();
        row.KindText.Should().Be("Crédito");
    }

    [Fact]
    public async Task Journal_ShowsAccountNamesAndSummary()
    {
        await OpenAsync(Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL")));
        await Statement.ReconcileCommand.ExecuteAsync(null);
        await Journal.RefreshAsync();

        var row = Journal.Rows.Should().ContainSingle().Subject;
        row.DebitText.Should().Be("4.2.1.01 · Tarifas bancárias");
        row.CreditText.Should().Be("1.1.1.02 · Bancos");
        row.AmountText.Should().Be("R$ 12,00");
        row.DateText.Should().Be("05/11/2026");
        row.StatusText.Should().Be("Sugerido");
        row.Description.Should().Be("TARIFA: TARIFA MENSAL");
        Journal.Summary.Should().Be("1 lançamento(s) · 0 confirmado(s) · 1 sugerido(s)");
    }

    [Fact]
    public async Task Journal_UnknownAccountFallsBackToTheCodeAndBrokenTablesDoNotBlockTheList()
    {
        await OpenAsync(Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL")));
        await Statement.ReconcileCommand.ExecuteAsync(null);
        _context.AccountingTables.FailWith = new AccountingTablesException("quebrada");

        await Journal.RefreshAsync();

        Journal.Rows.Single().DebitText.Should().Be("4.2.1.01");
        _context.Dialogs.Errors.Should().BeEmpty();
    }

    [Fact]
    public async Task Journal_ConfirmAndUndoToggleTheRowAndKeepTheFilterWorking()
    {
        await OpenAsync(Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL")));
        await Statement.ReconcileCommand.ExecuteAsync(null);
        await Journal.RefreshAsync();

        await Journal.Rows.Single().ConfirmCommand.ExecuteAsync(null);
        Journal.Rows.Single().StatusText.Should().Be("Confirmado");
        Journal.Summary.Should().Contain("1 confirmado(s)");

        Journal.OnlyPending = true;
        await Journal.RefreshAsync();
        Journal.Rows.Should().BeEmpty();
        Journal.ShowNoResultsNotice.Should().BeTrue();

        Journal.OnlyPending = false;
        await Journal.RefreshAsync();
        await Journal.Rows.Single().UnconfirmCommand.ExecuteAsync(null);
        Journal.Rows.Single().StatusText.Should().Be("Sugerido");
    }

    [Fact]
    public async Task Journal_ConfirmedEntrySurvivesANewReconciliation()
    {
        await OpenAsync(Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL")));
        await Statement.ReconcileCommand.ExecuteAsync(null);
        await Journal.RefreshAsync();
        await Journal.Rows.Single().ConfirmCommand.ExecuteAsync(null);

        await Statement.ReconcileCommand.ExecuteAsync(null);
        await Journal.RefreshAsync();

        Journal.Rows.Should().ContainSingle().Which.IsReviewed.Should().BeTrue();
    }

    [Fact]
    public async Task PeriodChange_ReloadsBothPagesWhileActive()
    {
        await OpenAsync(Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL")));

        await _context.Selection.SelectPeriodAsync(new YearMonth(2026, 10));
        await WaitAsync(() => Statement.Rows.Count == 0);

        Statement.Subtitle.Should().EndWith("10/2026");
        Statement.ShowEmptyNotice.Should().BeTrue();
        Statement.Deactivate();
        Journal.Deactivate();
        await _context.Selection.SelectPeriodAsync(new YearMonth(2026, 11));
        await Task.Delay(100, Xunit.TestContext.Current.CancellationToken);
        Statement.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task Navigation_OpensBothPagesFromTheMainWindow()
    {
        await _context.AddCompanyAsync();
        await _context.MainWindow.StartAsync();

        await _context.MainWindow.NavigateAsync(PageKeys.Statement, "Extrato bancário");
        _context.MainWindow.CurrentPage.Should().BeSameAs(Statement);
        await _context.MainWindow.NavigateAsync(PageKeys.Journal, "Lançamentos");
        _context.MainWindow.CurrentPage.Should().BeSameAs(Journal);
        _context.MainWindow.ShowSelectionBar.Should().BeTrue();
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(3);

        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20, Xunit.TestContext.Current.CancellationToken);
        }

        condition().Should().BeTrue();
    }
}
