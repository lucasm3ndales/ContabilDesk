using ContabilDesk.Core.History;
using AwesomeAssertions;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Periods;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Documents;

public sealed class DocumentMoveTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 30, 0, TimeSpan.FromHours(-3));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-move-{Guid.NewGuid():N}");
    private readonly FakeDocumentRepository _documents = new();
    private readonly FakeInvoiceRepository _invoices = new();
    private readonly FakeStatementRepository _statements = new();
    private readonly FakeJournalRepository _journal = new();
    private readonly FakeIssueRepository _issues = new();
    private readonly FakeDocumentStorage _storage = new();
    private readonly FakeAccountingTablesProvider _tables = new();
    private readonly InvoiceService _invoiceService;
    private readonly StatementService _statementService;
    private readonly ReconciliationService _reconciliation;
    private readonly DocumentService _service;
    private readonly Company _company = new() { Id = 1, Cnpj = InvoiceSamples.CompanyCnpj, LegalName = "Padaria" };
    private readonly Period _november = new() { Id = 10, CompanyId = 1, YearMonth = new YearMonth(2026, 11) };
    private readonly Period _october = new() { Id = 11, CompanyId = 1, YearMonth = new YearMonth(2026, 10) };
    private int _counter;

    public DocumentMoveTests()
    {
        Directory.CreateDirectory(_folder);
        var time = new FixedTimeProvider(Now);
        _invoiceService = new InvoiceService(_invoices, _issues, _documents, _storage, time);
        _statementService = new StatementService(_statements, _journal, _issues, _documents, _storage, time);
        _service = new DocumentService(_documents, _storage, [_invoiceService, _statementService], new HistoryService(new FakeProcessingRunRepository(), new FakePeriodRepository(), new FakeCompanyRepository(), _documents, time), time);
        _reconciliation = new ReconciliationService(_statementService, _statements, _journal, _issues, _invoiceService, _tables, new FakePeriodRepository(), new HistoryService(new FakeProcessingRunRepository(), new FakePeriodRepository(), new FakeCompanyRepository(), _documents, time), time);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private async Task<Document> ImportAsync(Period period, string content, string extension = "xml")
    {
        var path = Path.Combine(_folder, $"arquivo{++_counter}.{extension}");
        await File.WriteAllTextAsync(path, content);
        return (await _service.ImportAsync(_company, period, [path])).Single().Document!;
    }

    private Task<DocumentMoveResult> MoveAsync(Document document, Period source, Period target) => _service.MoveAsync(_company, source, target, document.Id);

    [Fact]
    public async Task Move_ChangesThePeriodAndTheStoredFolder()
    {
        var document = await ImportAsync(_november, InvoiceSamples.Nfe(number: 1, issuedAt: "2026-10-10T10:00:00-03:00"));

        var result = await MoveAsync(document, _november, _october);

        result.IsMoved.Should().BeTrue();
        result.Message.Should().Be("arquivo1.xml agora está em 10/2026.");
        var moved = _documents.Stored.Single();
        moved.PeriodId.Should().Be(_october.Id);
        moved.StoredPath.Should().Contain("/2026-10/");
        _storage.Contains(moved.StoredPath).Should().BeTrue();
        _storage.Moved.Should().ContainSingle();
        (await _service.ListAsync(_november.Id, trashedOnly: false)).Should().BeEmpty();
        (await _service.ListAsync(_october.Id, trashedOnly: false)).Should().ContainSingle();
    }

    [Fact]
    public async Task Move_Invoice_MovesTheNoteAndRecalculatesThePendingItems()
    {
        var document = await ImportAsync(_november, InvoiceSamples.Nfe(number: 1, issuedAt: "2026-10-10T10:00:00-03:00"));
        _issues.Stored.Should().ContainSingle(issue => issue.Code == InvoiceIssueCodes.OutsidePeriod && issue.PeriodId == _november.Id);

        await MoveAsync(document, _november, _october);

        (await _invoiceService.ListAsync(_november.Id)).Should().BeEmpty();
        (await _invoiceService.ListAsync(_october.Id)).Should().ContainSingle();
        _issues.Stored.Should().BeEmpty();
        _documents.Stored.Single().Message.Should().Be("Saída, nº 1");
    }

    [Fact]
    public async Task Move_Invoice_IssuedInTheTargetMonthStopsBeingOutsidePeriodAndOtherwiseStartsBeing()
    {
        var document = await ImportAsync(_october, InvoiceSamples.Nfe(number: 1, issuedAt: "2026-10-10T10:00:00-03:00"));
        _issues.Stored.Should().BeEmpty();

        await MoveAsync(document, _october, _november);

        _issues.Stored.Should().ContainSingle(issue => issue.Code == InvoiceIssueCodes.OutsidePeriod && issue.PeriodId == _november.Id);
        _documents.Stored.Single().Message.Should().Contain("1 pendência(s) fiscal(is) gerada(s)");
    }

    [Fact]
    public async Task Move_Invoice_RebuildsNumberingGapsInBothPeriods()
    {
        await ImportAsync(_november, InvoiceSamples.Nfe(number: 1));
        var middle = await ImportAsync(_october, InvoiceSamples.Nfe(number: 2, issuedAt: "2026-11-12T10:00:00-03:00"));
        await ImportAsync(_november, InvoiceSamples.Nfe(number: 3, issuedAt: "2026-11-20T10:00:00-03:00"));
        _issues.Stored.Should().Contain(issue => issue.Code == InvoiceIssueCodes.NumberingGap && issue.PeriodId == _november.Id);

        await MoveAsync(middle, _october, _november);

        _issues.Stored.Where(issue => issue.Code == InvoiceIssueCodes.NumberingGap).Should().BeEmpty();
    }

    [Fact]
    public async Task Move_Invoice_KeepsReviewedIssues()
    {
        var document = await ImportAsync(_november, InvoiceSamples.Nfe(number: 1, issuedAt: "2026-10-10T10:00:00-03:00"));
        _issues.Stored.Single().IsReviewed = true;

        await MoveAsync(document, _november, _october);

        _issues.Stored.Should().ContainSingle().Which.PeriodId.Should().Be(_november.Id);
    }

    [Fact]
    public async Task Move_DuplicateInTargetIsBlockedAndNothingChanges()
    {
        var content = InvoiceSamples.Nfe(number: 1);
        var inNovember = await ImportAsync(_november, content);
        var path = Path.Combine(_folder, "copia.xml");
        await File.WriteAllTextAsync(path, content);
        await _service.ImportAsync(_company, _october, [path]);

        var result = await MoveAsync(inNovember, _november, _october);

        result.IsMoved.Should().BeFalse();
        result.Message.Should().Be("Este arquivo já existe na competência de destino.");
        _documents.Stored.First().PeriodId.Should().Be(_november.Id);
        _storage.Moved.Should().BeEmpty();
    }

    [Fact]
    public async Task Move_TrashedDuplicateInTargetPointsToRestoring()
    {
        var content = InvoiceSamples.Nfe(number: 1);
        var inNovember = await ImportAsync(_november, content);
        var path = Path.Combine(_folder, "outra.xml");
        await File.WriteAllTextAsync(path, content);
        var inOctober = (await _service.ImportAsync(_company, _october, [path])).Single().Document!;
        await _service.TrashAsync(inOctober.Id);

        var result = await MoveAsync(inNovember, _november, _october);

        result.IsMoved.Should().BeFalse();
        result.Message.Should().Contain("lixeira da competência de destino");
    }

    [Fact]
    public async Task Move_RefusesTrashedUnknownWrongPeriodAndSamePeriod()
    {
        var document = await ImportAsync(_november, InvoiceSamples.Nfe(number: 1));

        (await _service.MoveAsync(_company, _november, _october, 999)).Message.Should().Be("O arquivo não foi encontrado nesta competência.");
        (await _service.MoveAsync(_company, _october, _november, document.Id)).IsMoved.Should().BeFalse();
        (await MoveAsync(document, _november, _november)).Message.Should().Be("O arquivo já está nessa competência.");

        await _service.TrashAsync(document.Id);
        (await MoveAsync(document, _november, _october)).Message.Should().Be("O arquivo está na lixeira. Restaure o arquivo antes de movê-lo.");
        _documents.Stored.Single().PeriodId.Should().Be(_november.Id);
    }

    [Fact]
    public async Task Move_FailedDocumentJustChangesPeriod()
    {
        var document = await ImportAsync(_november, "isto nao e um documento", "txt");
        document.Status.Should().Be(DocumentStatus.Failed);

        var result = await MoveAsync(document, _november, _october);

        result.IsMoved.Should().BeTrue();
        _documents.Stored.Single().Status.Should().Be(DocumentStatus.Failed);
    }

    [Fact]
    public async Task Move_DatabaseFailureMovesTheFileBack()
    {
        var document = await ImportAsync(_november, InvoiceSamples.Nfe(number: 1));
        var originalPath = _documents.Stored.Single().StoredPath;
        _documents.FailUpdateWith = new IOException("banco");

        var action = () => MoveAsync(document, _november, _october);

        await action.Should().ThrowAsync<IOException>();
        _storage.Contains(originalPath).Should().BeTrue();
        _storage.Moved.Should().HaveCount(2);
        _documents.Stored.Single().PeriodId.Should().Be(_november.Id);
    }

    [Fact]
    public async Task Move_Statement_MovesEntriesResetsClassificationAndDropsSuggestedJournal()
    {
        var document = await ImportAsync(_november, InvoiceSamples.Ofx(("20261005", "-12.00", "A1", "TARIFA MENSAL"), ("20261006", "-9.99", "A2", "COISA ESTRANHA")), "ofx");
        await _reconciliation.RunAsync(_company, _november);
        _journal.Stored.Should().ContainSingle();
        _issues.Stored.Should().Contain(issue => issue.Code == StatementIssueCodes.Unclassified);
        _issues.Stored.Should().Contain(issue => issue.Code == StatementIssueCodes.OutsidePeriod);

        var result = await MoveAsync(document, _november, _october);

        result.IsMoved.Should().BeTrue();
        _statements.Stored.Should().OnlyContain(entry => entry.PeriodId == _october.Id && entry.Classification == StatementClassification.None && entry.Category.Length == 0 && entry.AccountCode.Length == 0);
        _journal.Stored.Should().BeEmpty();
        _issues.Stored.Should().BeEmpty();
        (await _statementService.ListAsync(_october.Id)).Should().HaveCount(2);
        (await _statementService.ListAsync(_november.Id)).Should().BeEmpty();
    }

    [Fact]
    public async Task Move_Statement_KeepsOtherDocumentsEntriesAndIssuesInTheSourcePeriod()
    {
        await ImportAsync(_november, InvoiceSamples.Ofx(("20261105", "-5.55", "B1", "COISA UM")), "ofx");
        var wrong = await ImportAsync(_november, InvoiceSamples.Ofx(("20261006", "-9.99", "A2", "COISA DOIS")), "ofx");
        await _reconciliation.RunAsync(_company, _november);

        await MoveAsync(wrong, _november, _october);

        _statements.Stored.Count(entry => entry.PeriodId == _november.Id).Should().Be(1);
        _issues.Stored.Should().Contain(issue => issue.Code == StatementIssueCodes.Unclassified && issue.Description.Contains("COISA UM", StringComparison.Ordinal));
        _issues.Stored.Should().NotContain(issue => issue.Description.Contains("COISA DOIS", StringComparison.Ordinal) && issue.PeriodId == _november.Id);
    }

    [Fact]
    public async Task Move_Statement_BlockedWhileThereAreConfirmedJournalEntries()
    {
        var document = await ImportAsync(_november, InvoiceSamples.Ofx(("20261105", "-12.00", "A1", "TARIFA MENSAL")), "ofx");
        await _reconciliation.RunAsync(_company, _november);
        await _reconciliation.ConfirmAsync(_journal.Stored.Single().Id, true);

        var result = await MoveAsync(document, _november, _october);

        result.IsMoved.Should().BeFalse();
        result.Message.Should().Contain("1 lançamento(s) confirmado(s)").And.Contain("Desfaça a confirmação");
        _documents.Stored.Single().PeriodId.Should().Be(_november.Id);
        _statements.Stored.Single().PeriodId.Should().Be(_november.Id);

        await _reconciliation.ConfirmAsync(_journal.Stored.Single().Id, false);
        (await MoveAsync(document, _november, _october)).IsMoved.Should().BeTrue();
    }

    [Fact]
    public async Task Move_Statement_DropsMovementsThatAlreadyExistInTheTargetPeriod()
    {
        await ImportAsync(_october, InvoiceSamples.Ofx(("20261005", "-12.00", "A1", "TARIFA")), "ofx");
        var overlapping = await ImportAsync(_november, InvoiceSamples.Ofx(("20261005", "-12.00", "A1", "TARIFA"), ("20261007", "-20.00", "A2", "ALUGUEL")), "ofx");

        await MoveAsync(overlapping, _november, _october);

        _statements.Stored.Should().HaveCount(2);
        _statements.Stored.Should().OnlyContain(entry => entry.PeriodId == _october.Id);
        _documents.Stored.Last().Message.Should().Contain("1 já existente(s) na nova competência");
    }

    [Fact]
    public async Task Move_Pdf_RaisesTheConferenceIssueInTheNewPeriod()
    {
        var path = Path.Combine(_folder, "extrato.pdf");
        var builder = new UglyToad.PdfPig.Writer.PdfDocumentBuilder();
        var font = builder.AddStandard14Font(UglyToad.PdfPig.Fonts.Standard14Fonts.Standard14Font.Helvetica);
        builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4).AddText("05/10/2026 PIX RECEBIDO 100,00 C", 10, new UglyToad.PdfPig.Core.PdfPoint(40, 780), font);
        await File.WriteAllBytesAsync(path, builder.Build());
        var document = (await _service.ImportAsync(_company, _november, [path])).Single().Document!;

        await MoveAsync(document, _november, _october);

        _issues.Stored.Should().OnlyContain(issue => issue.PeriodId == _october.Id);
        _issues.Stored.Should().Contain(issue => issue.Code == StatementIssueCodes.PdfStatement);
        _issues.Stored.Should().NotContain(issue => issue.Code == StatementIssueCodes.OutsidePeriod);
    }
}
