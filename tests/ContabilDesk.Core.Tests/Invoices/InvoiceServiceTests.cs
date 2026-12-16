using ContabilDesk.Core.History;
using AwesomeAssertions;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Periods;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Invoices;

public sealed class InvoiceServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 30, 0, TimeSpan.FromHours(-3));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-invoice-{Guid.NewGuid():N}");
    private readonly FakeDocumentRepository _documents = new();
    private readonly FakeInvoiceRepository _invoices = new();
    private readonly FakeIssueRepository _issues = new();
    private readonly FakeDocumentStorage _storage = new();
    private readonly InvoiceService _invoiceService;
    private readonly DocumentService _service;
    private readonly Company _company = new() { Id = 1, Cnpj = InvoiceSamples.CompanyCnpj, LegalName = "Padaria" };
    private readonly Period _period = new() { Id = 10, CompanyId = 1, YearMonth = new YearMonth(2026, 11) };

    public InvoiceServiceTests()
    {
        Directory.CreateDirectory(_folder);
        var time = new FixedTimeProvider(Now);
        _invoiceService = new InvoiceService(_invoices, _issues, _documents, _storage, time);
        _service = new DocumentService(_documents, _storage, [_invoiceService], new HistoryService(new FakeProcessingRunRepository(), new FakePeriodRepository(), new FakeCompanyRepository(), _documents, time), time);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private async Task<DocumentImportResult> ImportAsync(string xml, string name = "nota.xml")
    {
        var path = Path.Combine(_folder, name);
        await File.WriteAllTextAsync(path, xml);
        return (await _service.ImportAsync(_company, _period, [path])).Single();
    }

    [Fact]
    public async Task OutgoingInvoice_IsSavedWithItemsAndTheDocumentBecomesValidated()
    {
        var result = await ImportAsync(InvoiceSamples.Nfe(number: 5));

        var invoice = _invoices.Stored.Should().ContainSingle().Subject;
        invoice.Direction.Should().Be(InvoiceDirection.Outgoing);
        invoice.CompanyId.Should().Be(1);
        invoice.PeriodId.Should().Be(10);
        invoice.DocumentId.Should().Be(result.Document!.Id);
        invoice.Number.Should().Be("5");
        invoice.TotalAmount.Should().Be(150m);
        invoice.Items.Should().HaveCount(2);
        var document = _documents.Stored.Single();
        document.Status.Should().Be(DocumentStatus.Validated);
        document.Message.Should().Be("Saída, nº 5");
        result.NeedsAttention.Should().BeFalse();
        _issues.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task IncomingInvoice_IsClassifiedByTheRecipientCnpj()
    {
        await ImportAsync(InvoiceSamples.Nfe(issuerCnpj: InvoiceSamples.OtherCnpj, recipientCnpj: InvoiceSamples.CompanyCnpj));

        _invoices.Stored.Single().Direction.Should().Be(InvoiceDirection.Incoming);
        _documents.Stored.Single().Message.Should().StartWith("Entrada");
    }

    [Fact]
    public async Task InvoiceOfAnotherCompany_FailsTheDocumentAndSavesNothing()
    {
        var result = await ImportAsync(InvoiceSamples.Nfe(issuerCnpj: InvoiceSamples.OtherCnpj, recipientCnpj: "90000103000144"));

        _invoices.Stored.Should().BeEmpty();
        var document = _documents.Stored.Single();
        document.Status.Should().Be(DocumentStatus.Failed);
        document.Message.Should().Contain("11.222.333/0001-81").And.Contain("não aparece");
        result.NeedsAttention.Should().BeTrue();
        result.Message.Should().Be(document.Message);
    }

    [Fact]
    public async Task InvoiceWithoutAccessKey_FailsTheDocument()
    {
        await ImportAsync(InvoiceSamples.Nfe(accessKey: "123").Replace("<chNFe>123</chNFe>", string.Empty, StringComparison.Ordinal));

        _documents.Stored.Single().Message.Should().Be(InvoiceReader.MissingKeyMessage);
        _documents.Stored.Single().Status.Should().Be(DocumentStatus.Failed);
    }

    [Fact]
    public async Task SameInvoiceInAnotherFile_FailsTheSecondDocumentAndKeepsOneInvoice()
    {
        await ImportAsync(InvoiceSamples.Nfe(number: 5), "a.xml");

        var second = await ImportAsync(InvoiceSamples.Nfe(number: 5) + "<!-- copia -->", "b.xml");

        second.Document!.Status.Should().Be(DocumentStatus.Failed);
        second.Document.Message.Should().Contain("nº 5").And.Contain("já foi lida");
        _invoices.Stored.Should().ContainSingle();
    }

    [Fact]
    public async Task InvoiceFromAnotherMonth_IsSavedButGeneratesAMediumFiscalIssue()
    {
        var result = await ImportAsync(InvoiceSamples.Nfe(number: 9, issuedAt: "2026-10-31T23:00:00-03:00"));

        _invoices.Stored.Should().ContainSingle();
        var issue = _issues.Stored.Should().ContainSingle().Subject;
        issue.Area.Should().Be(IssueArea.Fiscal);
        issue.Severity.Should().Be(IssueSeverity.Medium);
        issue.Code.Should().Be(InvoiceIssueCodes.OutsidePeriod);
        issue.Description.Should().Be("Nota nº 9 emitida em 31/10/2026, fora da competência 11/2026.");
        issue.PeriodId.Should().Be(10);
        issue.DocumentId.Should().Be(result.Document!.Id);
        issue.CreatedAt.Should().Be(new DateTime(2026, 12, 11, 10, 30, 0));
        issue.IsReviewed.Should().BeFalse();
        _documents.Stored.Single().Status.Should().Be(DocumentStatus.Validated);
        _documents.Stored.Single().Message.Should().Contain("1 pendência");
    }

    [Fact]
    public async Task ServiceTakenWithRetainedIss_GeneratesAnIssue()
    {
        await ImportAsync(InvoiceSamples.NfseAbrasf(number: 3, issuerCnpj: InvoiceSamples.OtherCnpj, takerCnpj: InvoiceSamples.CompanyCnpj, retained: "1"));

        var issue = _issues.Stored.Should().ContainSingle().Subject;
        issue.Code.Should().Be(InvoiceIssueCodes.RetainedIss);
        issue.Description.Should().Contain("ISS retido");
    }

    [Fact]
    public async Task ServiceProvidedWithRetainedIss_DoesNotGenerateAnIssue()
    {
        await ImportAsync(InvoiceSamples.NfseAbrasf(retained: "1"));

        _issues.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task ServiceTakenWithoutRetention_DoesNotGenerateAnIssue()
    {
        await ImportAsync(InvoiceSamples.NfseNational(issuerCnpj: InvoiceSamples.OtherCnpj, takerCnpj: InvoiceSamples.CompanyCnpj, retention: "1"));

        _issues.Stored.Should().BeEmpty();
        _invoices.Stored.Single().Direction.Should().Be(InvoiceDirection.Incoming);
    }

    [Fact]
    public async Task NumberingGap_InOwnInvoicesGeneratesALowIssueOnlyOnce()
    {
        await ImportAsync(InvoiceSamples.Nfe(number: 1), "1.xml");
        await ImportAsync(InvoiceSamples.Nfe(number: 4), "4.xml");
        await ImportAsync(InvoiceSamples.Nfe(number: 5), "5.xml");

        var issue = _issues.Stored.Should().ContainSingle().Subject;
        issue.Code.Should().Be(InvoiceIssueCodes.NumberingGap);
        issue.Severity.Should().Be(IssueSeverity.Low);
        issue.Description.Should().Be("Quebra de numeração (NF-e, série 1): faltam os números 2 a 3.");
    }

    [Fact]
    public async Task NumberingGap_SingleMissingNumberUsesTheSingularText()
    {
        await ImportAsync(InvoiceSamples.Nfe(number: 1), "1.xml");
        await ImportAsync(InvoiceSamples.Nfe(number: 3), "3.xml");

        _issues.Stored.Single().Description.Should().EndWith("faltam o número 2.");
    }

    [Fact]
    public async Task NumberingGap_FillingTheGapDoesNotRemoveTheIssueButConsecutiveNumbersDoNotCreateOne()
    {
        await ImportAsync(InvoiceSamples.Nfe(number: 1), "1.xml");
        await ImportAsync(InvoiceSamples.Nfe(number: 2), "2.xml");
        await ImportAsync(InvoiceSamples.Nfe(number: 3), "3.xml");

        _issues.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task NumberingGap_IsCheckedPerSeriesAndOnlyForOwnInvoices()
    {
        await ImportAsync(InvoiceSamples.Nfe(number: 1, series: "1"), "a.xml");
        await ImportAsync(InvoiceSamples.Nfe(number: 9, series: "2"), "b.xml");
        await ImportAsync(InvoiceSamples.Nfe(number: 100, issuerCnpj: InvoiceSamples.OtherCnpj, recipientCnpj: InvoiceSamples.CompanyCnpj), "c.xml");
        await ImportAsync(InvoiceSamples.Nfe(number: 300, issuerCnpj: InvoiceSamples.OtherCnpj, recipientCnpj: InvoiceSamples.CompanyCnpj), "d.xml");

        _issues.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task NumberingGap_HugeJumpsAreIgnoredInsteadOfListingThousandsOfNumbers()
    {
        await ImportAsync(InvoiceSamples.Nfe(number: 1), "1.xml");
        await ImportAsync(InvoiceSamples.Nfe(number: 5000), "5000.xml");

        _issues.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task List_HidesInvoicesOfTrashedDocumentsAndShowsThemAgainAfterRestore()
    {
        var result = await ImportAsync(InvoiceSamples.Nfe(number: 5));
        (await _invoiceService.ListAsync(10)).Should().ContainSingle();

        await _service.TrashAsync(result.Document!.Id);
        (await _invoiceService.ListAsync(10)).Should().BeEmpty();

        await _service.RestoreAsync(result.Document.Id);
        (await _invoiceService.ListAsync(10)).Should().ContainSingle();
    }

    [Fact]
    public async Task NonInvoiceDocuments_AreNotProcessed()
    {
        await ImportAsync("OFXHEADER:100\n<OFX>", "extrato.ofx");

        _invoices.Stored.Should().BeEmpty();
        _documents.Stored.Single().Status.Should().Be(DocumentStatus.Received);
    }

    [Fact]
    public async Task Nfse_BothLayoutsAreProcessedFromUpload()
    {
        await ImportAsync(InvoiceSamples.NfseAbrasf(number: 1), "a.xml");
        await ImportAsync(InvoiceSamples.NfseNational(number: 2), "b.xml");

        _invoices.Stored.Select(invoice => invoice.Kind).Should().Equal(DocumentKind.NFSe, DocumentKind.NFSe);
        _documents.Stored.Should().OnlyContain(document => document.Status == DocumentStatus.Validated);
    }

    [Theory]
    [InlineData("11222333000181", "99999999000199", InvoiceDirection.Outgoing)]
    [InlineData("99999999000199", "11222333000181", InvoiceDirection.Incoming)]
    [InlineData("11222333000181", "11222333000181", InvoiceDirection.Outgoing)]
    public void Classify_IssuerWinsThenRecipient(string issuer, string recipient, InvoiceDirection expected)
    {
        var parsed = new ParsedInvoice(DocumentKind.NFe, "k", "1", "1", default, issuer, string.Empty, recipient, string.Empty, 0, 0, 0, 0, 0, 0, 0, false, []);

        InvoiceService.Classify("11222333000181", parsed).Should().Be(expected);
    }

    [Fact]
    public void Classify_UnrelatedCompanyIsNull()
    {
        var parsed = new ParsedInvoice(DocumentKind.NFe, "k", "1", "1", default, "1", string.Empty, "2", string.Empty, 0, 0, 0, 0, 0, 0, 0, false, []);

        InvoiceService.Classify("11222333000181", parsed).Should().BeNull();
    }
}
