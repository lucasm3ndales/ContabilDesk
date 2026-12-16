using AwesomeAssertions;
using ClosedXML.Excel;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.History;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Issues;
using ContabilDesk.Core.Obligations;
using ContabilDesk.Core.Payroll;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Review;
using ContabilDesk.Core.Settings;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Review;

public sealed class ReviewExportServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 30, 0, TimeSpan.FromHours(-3));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-review-{Guid.NewGuid():N}");
    private readonly FakeDocumentRepository _documents = new();
    private readonly FakeSettingStore _settings = new();
    private readonly FakeProcessingRunRepository _runs = new();
    private readonly FakeAccountingTablesProvider _tables = new();
    private readonly DocumentService _documentService;
    private readonly ReconciliationService _reconciliation;
    private readonly ReviewExportService _service;
    private readonly Company _company = new() { Id = 1, Cnpj = InvoiceSamples.CompanyCnpj, LegalName = "Padaria <Pão>/Quente", TaxRegime = TaxRegime.SimplesNacional };
    private readonly Period _period = new() { Id = 10, CompanyId = 1, YearMonth = new YearMonth(2026, 11) };

    public ReviewExportServiceTests()
    {
        Directory.CreateDirectory(_folder);
        var time = new FixedTimeProvider(Now);
        var invoices = new FakeInvoiceRepository();
        var issues = new FakeIssueRepository();
        var statements = new FakeStatementRepository();
        var journal = new FakeJournalRepository();
        var storage = new FakeDocumentStorage();
        var periods = new FakePeriodRepository();
        var history = new HistoryService(_runs, periods, new FakeCompanyRepository(), _documents, time);
        var invoiceService = new InvoiceService(invoices, issues, _documents, storage, time);
        var statementService = new StatementService(statements, journal, issues, _documents, storage, time);
        var payroll = new PayrollService(new FakePayrollRepository(), new FakePayrollTablesProvider(), issues, _documents, storage, history, time);
        _documentService = new DocumentService(_documents, storage, [invoiceService, statementService, payroll], history, time);
        _reconciliation = new ReconciliationService(statementService, statements, journal, issues, invoiceService, _tables, periods, history, time);
        var obligations = new ObligationService(new FakeObligationCatalogProvider(), new FakeObligationRepository(), storage, history, time);
        _service = new ReviewExportService(_documentService, invoiceService, _reconciliation, payroll, new IssueService(issues, _documents), obligations, _tables, _settings, history, time);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private async Task ImportAsync(string name, byte[] content)
    {
        var path = Path.Combine(_folder, name);
        await File.WriteAllBytesAsync(path, content);
        await _documentService.ImportAsync(_company, _period, [path]);
    }

    private Task ImportAsync(string name, string content) => ImportAsync(name, System.Text.Encoding.UTF8.GetBytes(content));

    private Task<string> ExportAsync() => _service.ExportAsync(_company, _period, Path.Combine(_folder, "saidas"));

    private static List<string> Line(IXLWorksheet sheet, int row) =>
        Enumerable.Range(1, sheet.LastColumnUsed()!.ColumnNumber()).Select(column => sheet.Cell(row, column).GetFormattedString()).ToList();

    [Fact]
    public async Task Export_WritesEverySheetWithTheReviewColumns()
    {
        await ImportAsync("nota.xml", InvoiceSamples.Nfe(number: 5, total: "1234.56"));
        await ImportAsync("extrato.ofx", InvoiceSamples.Ofx(("20261112", "1234.56", "A1", "PIX RECEBIDO"), ("20261113", "-9.90", "A2", "=CMD()")));
        await ImportAsync("folha.xlsx", PayrollSamples.Spreadsheet(["Maria", 3000m]));
        await _reconciliation.RunAsync(_company, _period);

        var path = await ExportAsync();

        using var workbook = new XLWorkbook(path);
        workbook.Worksheets.Select(sheet => sheet.Name).Should().Equal(
            ReviewWorkbook.SummarySheet,
            ReviewWorkbook.IssuesSheet,
            ReviewWorkbook.InvoicesSheet,
            ReviewWorkbook.StatementSheet,
            ReviewWorkbook.JournalSheet,
            ReviewWorkbook.PayrollSheet,
            ReviewWorkbook.ObligationsSheet);

        foreach (var sheet in workbook.Worksheets.Skip(1))
        {
            Line(sheet, 1).TakeLast(2).Should().Equal(ReviewWorkbook.ReviewedColumn, ReviewWorkbook.NoteColumn);
        }

        var invoice = workbook.Worksheet(ReviewWorkbook.InvoicesSheet);
        invoice.Cell(2, 3).GetString().Should().Be("5");
        invoice.Cell(2, 10).GetValue<decimal>().Should().Be(1234.56m);
        var journal = workbook.Worksheet(ReviewWorkbook.JournalSheet);
        journal.Cell(2, 2).GetString().Should().Be("1.1.1.02 · Bancos");
        journal.Cell(2, 7).GetString().Should().Be("N");
        workbook.Worksheet(ReviewWorkbook.PayrollSheet).Cell(2, 1).GetString().Should().Be("Maria");
        workbook.Worksheet(ReviewWorkbook.ObligationsSheet).Cell(2, 1).GetString().Should().Be("PGDAS-D");
        workbook.Worksheet(ReviewWorkbook.SummarySheet).Cell(3, 2).GetString().Should().Be("Simples Nacional");
    }

    [Fact]
    public async Task Export_KeepsTextThatLooksLikeAFormulaAsText()
    {
        await ImportAsync("extrato.ofx", InvoiceSamples.Ofx(("20261113", "-9.90", "A2", "=1+1")));

        var path = await ExportAsync();

        using var workbook = new XLWorkbook(path);
        var cell = workbook.Worksheet(ReviewWorkbook.StatementSheet).Cell(2, 2);
        cell.HasFormula.Should().BeFalse();
        cell.GetString().Should().Be("=1+1");
    }

    [Fact]
    public async Task Export_NeverOverwritesAPreviousSpreadsheet()
    {
        var first = await ExportAsync();
        var second = await ExportAsync();
        var third = await ExportAsync();

        Path.GetFileName(first).Should().Be("REVISAO_Padaria__Pão__Quente_2026-11.xlsx");
        Path.GetFileName(second).Should().Be("REVISAO_Padaria__Pão__Quente_2026-11_20261211-103000.xlsx");
        third.Should().NotBe(second);
        File.Exists(first).Should().BeTrue();
    }

    [Fact]
    public async Task Export_UsesTheConfiguredOutputFolderAndRecordsTheHistory()
    {
        var configured = Path.Combine(_folder, "escolhida");
        await _settings.SetAsync(SettingKeys.OutputFolder, configured);

        var path = await ExportAsync();

        Path.GetDirectoryName(path).Should().Be(configured);
        _runs.Stored.Should().ContainSingle(run => run.Kind == RunKind.ReviewExport);
    }

    [Fact]
    public async Task Export_StillWorksWithoutAccountNames()
    {
        _tables.FailWith = new AccountingTablesException("sem tabelas");

        var path = await ExportAsync();

        File.Exists(path).Should().BeTrue();
    }
}
