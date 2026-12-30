using ContabilDesk.Core.History;
using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Periods;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Documents;

public sealed class DocumentServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 30, 0, TimeSpan.FromHours(-3));
    private static readonly string NfeXml = InvoiceSamples.Nfe();

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-docs-{Guid.NewGuid():N}");
    private readonly FakeDocumentRepository _repository = new();
    private readonly FakeDocumentStorage _storage = new();
    private readonly FakeInvoiceRepository _invoices = new();
    private readonly FakeIssueRepository _issues = new();
    private readonly DocumentService _service;
    private readonly Company _company = new() { Id = 1, Cnpj = "11222333000181", LegalName = "Padaria" };
    private readonly Period _period = new() { Id = 10, CompanyId = 1, YearMonth = new YearMonth(2026, 11) };

    public DocumentServiceTests()
    {
        Directory.CreateDirectory(_folder);
        var time = new FixedTimeProvider(Now);
        _service = new DocumentService(_repository, _storage, [new InvoiceService(_invoices, _issues, _repository, _storage, time), new StatementService(new FakeStatementRepository(), new FakeJournalRepository(), _issues, _repository, _storage, time)], new HistoryService(new FakeProcessingRunRepository(), new FakePeriodRepository(), new FakeCompanyRepository(), _repository, time), time);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Write(string name, string content) => Write(name, Encoding.UTF8.GetBytes(content));

    private string Write(string name, byte[] content)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, content);
        return path;
    }

    private Task<IReadOnlyList<DocumentImportResult>> ImportAsync(params string[] paths) => _service.ImportAsync(_company, _period, paths);

    [Fact]
    public async Task Import_StoresTheFileWithHashSizeKindAndLocalTime()
    {
        var path = Write("nota.xml", NfeXml);
        var expectedHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(NfeXml)));

        var results = await ImportAsync(path);

        var result = results.Should().ContainSingle().Subject;
        result.Outcome.Should().Be(DocumentImportOutcome.Added);
        var stored = _repository.Stored.Should().ContainSingle().Subject;
        stored.PeriodId.Should().Be(10);
        stored.OriginalName.Should().Be("nota.xml");
        stored.Sha256Hash.Should().Be(expectedHash).And.HaveLength(64);
        stored.Size.Should().Be(Encoding.UTF8.GetByteCount(NfeXml));
        stored.Kind.Should().Be(DocumentKind.NFe);
        stored.Status.Should().Be(DocumentStatus.Validated);
        stored.UploadedAt.Should().Be(new DateTime(2026, 12, 11, 10, 30, 0));
        stored.StoredPath.Should().Be($"11222333000181/2026-11/{expectedHash[..12]}_nota.xml");
        _storage.Stored.Should().ContainSingle().Which.Should().Be((path, "11222333000181", new YearMonth(2026, 11), expectedHash, "nota.xml"));
    }

    [Fact]
    public async Task Import_NeverChangesTheOriginalFile()
    {
        var path = Write("nota.xml", NfeXml);
        var before = File.ReadAllBytes(path);
        var modified = File.GetLastWriteTimeUtc(path);

        await ImportAsync(path);

        File.ReadAllBytes(path).Should().Equal(before);
        File.GetLastWriteTimeUtc(path).Should().Be(modified);
    }

    [Fact]
    public async Task Import_SameContentTwiceIsBlockedEvenWithAnotherName()
    {
        var first = Write("a.xml", NfeXml);
        var second = Write("copia-de-a.xml", NfeXml);

        await ImportAsync(first);
        var results = await ImportAsync(second);

        var result = results.Should().ContainSingle().Subject;
        result.Outcome.Should().Be(DocumentImportOutcome.Duplicate);
        result.Message.Should().Be("Este arquivo já foi enviado nesta competência.");
        result.Document!.OriginalName.Should().Be("a.xml");
        _repository.Stored.Should().ContainSingle();
        _storage.Stored.Should().ContainSingle();
    }

    [Fact]
    public async Task Import_SameFileTwiceInTheSameBatchIsAddedOnce()
    {
        var path = Write("a.xml", NfeXml);

        var results = await ImportAsync(path, path);

        results.Select(result => result.Outcome).Should().Equal(DocumentImportOutcome.Added, DocumentImportOutcome.Duplicate);
        _repository.Stored.Should().ContainSingle();
    }

    [Fact]
    public async Task Import_SameContentInAnotherPeriodIsAllowed()
    {
        var path = Write("a.xml", NfeXml);
        await ImportAsync(path);
        var other = new Period { Id = 11, CompanyId = 1, YearMonth = new YearMonth(2026, 12) };

        var results = await _service.ImportAsync(_company, other, [path]);

        results.Single().Outcome.Should().Be(DocumentImportOutcome.Added);
        _repository.Stored.Should().HaveCount(2);
    }

    [Fact]
    public async Task Import_DuplicateOfATrashedFileTellsToRestoreIt()
    {
        var path = Write("a.xml", NfeXml);
        var added = (await ImportAsync(path)).Single().Document!;
        await _service.TrashAsync(added.Id);

        var result = (await ImportAsync(path)).Single();

        result.Outcome.Should().Be(DocumentImportOutcome.Duplicate);
        result.Message.Should().Contain("lixeira").And.Contain("Restaure");
        _repository.Stored.Should().ContainSingle();
    }

    [Fact]
    public async Task Import_UnrecognizedTypeIsKeptAsFailedWithTheReason()
    {
        var path = Write("dados.csv", "a;b;c");

        var result = (await ImportAsync(path)).Single();

        result.Outcome.Should().Be(DocumentImportOutcome.Added);
        result.NeedsAttention.Should().BeTrue();
        var stored = _repository.Stored.Single();
        stored.Kind.Should().Be(DocumentKind.Unknown);
        stored.Status.Should().Be(DocumentStatus.Failed);
        stored.Message.Should().Be(DocumentKindDetector.UnknownMessage);
    }

    [Fact]
    public async Task Import_EmptyFileIsKeptAsFailed()
    {
        var path = Write("vazio.xml", []);

        await ImportAsync(path);

        var stored = _repository.Stored.Single();
        stored.Status.Should().Be(DocumentStatus.Failed);
        stored.Message.Should().Be(DocumentKindDetector.EmptyMessage);
        stored.Size.Should().Be(0);
    }

    [Fact]
    public async Task Import_PdfIsReceivedButAsksForConference()
    {
        var path = Write("scan0001.pdf", "%PDF-1.7 conteudo");

        var result = (await ImportAsync(path)).Single();

        result.NeedsAttention.Should().BeFalse();
        var stored = _repository.Stored.Single();
        stored.Kind.Should().Be(DocumentKind.Pdf);
        stored.Status.Should().Be(DocumentStatus.Received);
        stored.Message.Should().Be(DocumentKindDetector.PdfMessage);
        stored.NeedsConference.Should().BeTrue();
    }

    [Fact]
    public async Task Import_MissingFileIsRejectedWithoutStoringAnything()
    {
        var results = await ImportAsync(Path.Combine(_folder, "nao-existe.xml"));

        var result = results.Single();
        result.Outcome.Should().Be(DocumentImportOutcome.Rejected);
        result.FileName.Should().Be("nao-existe.xml");
        result.Message.Should().Contain("Não foi possível ler");
        _repository.Stored.Should().BeEmpty();
        _storage.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Import_OneBadFileDoesNotStopTheOthers()
    {
        var good = Write("a.xml", NfeXml);
        var missing = Path.Combine(_folder, "sumiu.xml");
        var other = Write("b.ofx", "OFXHEADER:100\n<OFX>");

        var results = await ImportAsync(good, missing, other);

        results.Select(result => result.Outcome).Should().Equal(DocumentImportOutcome.Added, DocumentImportOutcome.Rejected, DocumentImportOutcome.Added);
        _repository.Stored.Select(document => document.Kind).Should().Equal(DocumentKind.NFe, DocumentKind.Ofx);
    }

    [Fact]
    public async Task Import_DirectoryPathIsRejected()
    {
        var results = await ImportAsync(_folder);

        results.Single().Outcome.Should().Be(DocumentImportOutcome.Rejected);
    }

    [Fact]
    public async Task Import_StorageFailureIsNotSwallowedAsAReadProblem()
    {
        _storage.FailWith = new InvalidOperationException("storage quebrou");
        var path = Write("a.xml", NfeXml);

        var action = () => ImportAsync(path);

        await action.Should().ThrowAsync<InvalidOperationException>();
        _repository.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Import_StorageIoFailureIsReportedAsRejected()
    {
        _storage.FailWith = new IOException("disco cheio");
        var path = Write("a.xml", NfeXml);

        var result = (await ImportAsync(path)).Single();

        result.Outcome.Should().Be(DocumentImportOutcome.Rejected);
        _repository.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Trash_MarksAsTrashedRemembersTheStatusAndListsOnlyInTheTrash()
    {
        var added = (await ImportAsync(Write("a.xml", NfeXml))).Single().Document!;

        await _service.TrashAsync(added.Id);

        var stored = _repository.Stored.Single();
        stored.Status.Should().Be(DocumentStatus.Trashed);
        stored.PreviousStatus.Should().Be(DocumentStatus.Validated);
        (await _service.ListAsync(10, trashedOnly: false)).Should().BeEmpty();
        (await _service.ListAsync(10, trashedOnly: true)).Should().ContainSingle();
        File.Exists(Path.Combine(_folder, "a.xml")).Should().BeTrue();
    }

    [Fact]
    public async Task Restore_ReturnsToThePreviousStatus()
    {
        var added = (await ImportAsync(Write("dados.csv", "a;b"))).Single().Document!;
        await _service.TrashAsync(added.Id);

        await _service.RestoreAsync(added.Id);

        var stored = _repository.Stored.Single();
        stored.Status.Should().Be(DocumentStatus.Failed);
        stored.PreviousStatus.Should().BeNull();
        (await _service.ListAsync(10, trashedOnly: false)).Should().ContainSingle();
    }

    [Fact]
    public async Task Trash_AndRestore_IgnoreUnknownOrAlreadyHandledDocuments()
    {
        var added = (await ImportAsync(Write("a.xml", NfeXml))).Single().Document!;

        await _service.TrashAsync(999);
        await _service.RestoreAsync(999);
        await _service.RestoreAsync(added.Id);
        await _service.TrashAsync(added.Id);
        await _service.TrashAsync(added.Id);

        var stored = _repository.Stored.Single();
        stored.Status.Should().Be(DocumentStatus.Trashed);
        stored.PreviousStatus.Should().Be(DocumentStatus.Validated);
    }

    [Fact]
    public async Task List_ReturnsNewestFirstOnlyForThePeriod()
    {
        await ImportAsync(Write("a.xml", NfeXml));
        await ImportAsync(Write("b.ofx", "OFXHEADER:100\n<OFX>"));
        await _service.ImportAsync(_company, new Period { Id = 11, CompanyId = 1, YearMonth = new YearMonth(2026, 12) }, [Write("c.xml", InvoiceSamples.Nfe(number: 2, model: "65"))]);

        var list = await _service.ListAsync(10, trashedOnly: false);

        list.Select(document => document.OriginalName).Should().Equal("b.ofx", "a.xml");
    }

    [Fact]
    public async Task Import_RepositoryFailureBubblesUp()
    {
        _repository.FailWith = new InvalidOperationException("banco fora do ar");
        var path = Write("a.xml", NfeXml);

        var action = () => ImportAsync(path);

        await action.Should().ThrowAsync<InvalidOperationException>();
    }
}
