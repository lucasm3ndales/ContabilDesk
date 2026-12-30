using ContabilDesk.Core.History;
using AwesomeAssertions;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Periods;
using ContabilDesk.Tests.Shared;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace ContabilDesk.Core.Tests.Accounting;

public sealed class StatementServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 30, 0, TimeSpan.FromHours(-3));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-stmt-{Guid.NewGuid():N}");
    private readonly FakeDocumentRepository _documents = new();
    private readonly FakeStatementRepository _statements = new();
    private readonly FakeJournalRepository _journal = new();
    private readonly FakeIssueRepository _issues = new();
    private readonly FakeDocumentStorage _storage = new();
    private readonly StatementService _statementService;
    private readonly DocumentService _service;
    private readonly Company _company = new() { Id = 1, Cnpj = InvoiceSamples.CompanyCnpj, LegalName = "Padaria" };
    private readonly Period _period = new() { Id = 10, CompanyId = 1, YearMonth = new YearMonth(2026, 11) };

    public StatementServiceTests()
    {
        Directory.CreateDirectory(_folder);
        var time = new FixedTimeProvider(Now);
        _statementService = new StatementService(_statements, _journal, _issues, _documents, _storage, time);
        _service = new DocumentService(_documents, _storage, [_statementService], new HistoryService(new FakeProcessingRunRepository(), new FakePeriodRepository(), new FakeCompanyRepository(), _documents, time), time);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private async Task<DocumentImportResult> ImportAsync(string content, string name = "extrato.ofx")
    {
        var path = Path.Combine(_folder, name);
        await File.WriteAllTextAsync(path, content);
        return (await _service.ImportAsync(_company, _period, [path])).Single();
    }

    private async Task<DocumentImportResult> ImportPdfAsync(string name, params string[] lines)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        var y = 780.0;

        foreach (var line in lines)
        {
            page.AddText(line, 10, new PdfPoint(40, y), font);
            y -= 16;
        }

        var path = Path.Combine(_folder, name);
        await File.WriteAllBytesAsync(path, builder.Build());
        return (await _service.ImportAsync(_company, _period, [path])).Single();
    }

    [Fact]
    public async Task Ofx_StoresEntriesAndValidatesTheDocument()
    {
        var result = await ImportAsync(InvoiceSamples.Ofx(("20261105", "-10.00", "A1", "TARIFA"), ("20261106", "100.00", "A2", "PIX RECEBIDO")));

        _statements.Stored.Should().HaveCount(2);
        var first = _statements.Stored[0];
        first.PeriodId.Should().Be(10);
        first.DocumentId.Should().Be(result.Document!.Id);
        first.Source.Should().Be(StatementSource.Ofx);
        first.Classification.Should().Be(StatementClassification.None);
        first.IsUncertain.Should().BeFalse();
        var document = _documents.Stored.Single();
        document.Status.Should().Be(DocumentStatus.Validated);
        document.Message.Should().Be("2 movimento(s): 1 crédito(s), 1 débito(s)");
        _issues.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Ofx_SecondFileWithTheSameTransactionsDoesNotDuplicateThem()
    {
        await ImportAsync(InvoiceSamples.Ofx(("20261105", "-10.00", "A1", "TARIFA")), "a.ofx");

        await ImportAsync(InvoiceSamples.Ofx(("20261105", "-10.00", "A1", "TARIFA"), ("20261107", "-20.00", "A3", "ALUGUEL")), "b.ofx");

        _statements.Stored.Should().HaveCount(2);
        _documents.Stored.Last().Message.Should().Contain("1 já existente");
    }

    [Fact]
    public async Task Ofx_SameIdentifierWithDifferentAmountIsAnotherTransaction()
    {
        await ImportAsync(InvoiceSamples.Ofx(("20261105", "-10.00", "A1", "X")), "a.ofx");
        await ImportAsync(InvoiceSamples.Ofx(("20261105", "-11.00", "A1", "X")), "b.ofx");

        _statements.Stored.Should().HaveCount(2);
    }

    [Fact]
    public async Task Ofx_EntriesOutsideThePeriodRaiseALowAccountingIssue()
    {
        await ImportAsync(InvoiceSamples.Ofx(("20261031", "-10.00", "A1", "X"), ("20261105", "-10.00", "A2", "Y")));

        var issue = _issues.Stored.Should().ContainSingle().Subject;
        issue.Area.Should().Be(IssueArea.Accounting);
        issue.Severity.Should().Be(IssueSeverity.Low);
        issue.Code.Should().Be(StatementIssueCodes.OutsidePeriod);
        issue.Description.Should().Contain("1 movimento(s)").And.Contain("11/2026");
    }

    [Fact]
    public async Task Ofx_BrokenFileFailsTheDocumentWithTheReason()
    {
        var result = await ImportAsync(InvoiceSamples.Ofx(("20261105", "-10,00", "A1", "X")));

        _statements.Stored.Should().BeEmpty();
        _documents.Stored.Single().Status.Should().Be(DocumentStatus.Failed);
        _documents.Stored.Single().Message.Should().Contain("Valor inválido");
        result.NeedsAttention.Should().BeTrue();
    }

    [Fact]
    public async Task Ofx_FileWithoutTransactionsFailsTheDocument()
    {
        await ImportAsync("OFXHEADER:100\n<OFX></OFX>");

        _documents.Stored.Single().Message.Should().Be(OfxReader.EmptyMessage);
    }

    [Fact]
    public async Task Pdf_IsValidatedButAlwaysAsksForConferenceWithAnIssue()
    {
        var result = await ImportPdfAsync("extrato_novembro.pdf", "05/11/2026 PIX RECEBIDO JOAO 100,00 C", "06/11/2026 TARIFA MENSAL 20,00 D");

        _statements.Stored.Should().HaveCount(2);
        _statements.Stored.Should().OnlyContain(entry => entry.Source == StatementSource.Pdf && !entry.IsUncertain);
        var document = _documents.Stored.Single();
        document.Message.Should().StartWith("PDF lido, sem movimentos incertos.");
        document.NeedsConference.Should().BeFalse();
        result.NeedsAttention.Should().BeFalse();
        var issue = _issues.Stored.Should().ContainSingle().Subject;
        issue.Code.Should().Be(StatementIssueCodes.PdfStatement);
        issue.Severity.Should().Be(IssueSeverity.Medium);
        issue.Description.Should().Contain("PDF, conferir").And.Contain("extrato_novembro.pdf");
    }

    [Fact]
    public async Task Pdf_UncertainSignsRaiseTheirOwnIssue()
    {
        await ImportPdfAsync("extrato.pdf", "05/11/2026 DEPOSITO EM CONTA 100,00", "06/11/2026 PAGTO LUZ 20,00");

        _statements.Stored.Should().OnlyContain(entry => entry.IsUncertain);
        _documents.Stored.Single().NeedsConference.Should().BeTrue();
        _documents.Stored.Single().Message.Should().StartWith("PDF, conferir.");
        _issues.Stored.Select(issue => issue.Code).Should().BeEquivalentTo([StatementIssueCodes.PdfStatement, StatementIssueCodes.UncertainSign]);
        _issues.Stored.Single(issue => issue.Code == StatementIssueCodes.UncertainSign).Description.Should().Contain("2 movimento(s) com sinal incerto");
    }

    [Fact]
    public async Task Pdf_WithoutRecognizedMovementsFailsTheDocument()
    {
        await ImportPdfAsync("extrato.pdf", "Relatorio sem movimentos");

        _documents.Stored.Single().Status.Should().Be(DocumentStatus.Failed);
        _documents.Stored.Single().Message.Should().Be(PdfStatementReader.NoEntriesMessage);
        _statements.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task PlainPdfWithUnknownName_IsNotProcessedAsAStatement()
    {
        await ImportPdfAsync("scan0001.pdf", "05/11/2026 PIX RECEBIDO JOAO 100,00 C");

        _statements.Stored.Should().BeEmpty();
        _documents.Stored.Single().Status.Should().Be(DocumentStatus.Received);
    }

    [Fact]
    public async Task List_HidesEntriesOfTrashedDocuments()
    {
        var result = await ImportAsync(InvoiceSamples.Ofx(("20261105", "-10.00", "A1", "X")));
        (await _statementService.ListAsync(10)).Should().ContainSingle();

        await _service.TrashAsync(result.Document!.Id);

        (await _statementService.ListAsync(10)).Should().BeEmpty();
        await _service.RestoreAsync(result.Document.Id);
        (await _statementService.ListAsync(10)).Should().ContainSingle();
    }

    [Fact]
    public void CanProcess_OnlyStatementKinds()
    {
        _statementService.CanProcess(DocumentKind.Ofx).Should().BeTrue();
        _statementService.CanProcess(DocumentKind.PdfStatement).Should().BeTrue();
        _statementService.CanProcess(DocumentKind.Pdf).Should().BeFalse();
        _statementService.CanProcess(DocumentKind.NFe).Should().BeFalse();
    }
}
