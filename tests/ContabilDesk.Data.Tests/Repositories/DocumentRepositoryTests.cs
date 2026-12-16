using ContabilDesk.Core.History;
using AwesomeAssertions;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Tests.Shared;
using ContabilDesk.Core.Periods;
using ContabilDesk.Data.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Tests.Repositories;

public class DocumentRepositoryTests : IAsyncLifetime
{
    private TestDatabase _database = null!;
    private PeriodRepository _periods = null!;
    private DocumentRepository _documents = null!;
    private Company _company = null!;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        _periods = new PeriodRepository(_database.ContextFactory);
        _documents = new DocumentRepository(_database.ContextFactory);
        var companies = new CompanyRepository(_database.ContextFactory);
        _company = new Company { Cnpj = "11222333000181", LegalName = "Padaria", TaxRegime = TaxRegime.LucroReal };
        await companies.AddAsync(_company);
    }

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private async Task<Period> CreatePeriodAsync(int year = 2026, int month = 11)
    {
        var period = new Period { CompanyId = _company.Id, YearMonth = new YearMonth(year, month), Status = PeriodStatus.Open };
        await _periods.AddAsync(period);
        return period;
    }

    private static Document Create(int periodId, string name, string hash, DocumentStatus status = DocumentStatus.Received) => new()
    {
        PeriodId = periodId,
        OriginalName = name,
        StoredPath = $"11222333000181/2026-11/{hash.PadRight(12, '0')[..12]}_{name}",
        Sha256Hash = hash.PadRight(64, '0'),
        Kind = DocumentKind.NFe,
        Size = 1234,
        UploadedAt = new DateTime(2026, 12, 11, 10, 30, 0),
        Status = status,
        Message = "mensagem"
    };

    [Fact]
    public async Task Period_IsStoredAndFoundByCompanyAndMonth()
    {
        var period = await CreatePeriodAsync(2026, 11);

        var found = await _periods.FindAsync(_company.Id, new YearMonth(2026, 11));

        found.Should().NotBeNull();
        found!.Id.Should().Be(period.Id);
        found.YearMonth.Should().Be(new YearMonth(2026, 11));
        found.Status.Should().Be(PeriodStatus.Open);
        (await _periods.FindAsync(_company.Id, new YearMonth(2026, 12))).Should().BeNull();
        (await _periods.FindAsync(_company.Id + 1, new YearMonth(2026, 11))).Should().BeNull();
    }

    [Fact]
    public async Task Period_IsStoredAsReadableTextAndIsUniquePerCompanyAndMonth()
    {
        await CreatePeriodAsync(2026, 1);

        await using (var context = await _database.ContextFactory.CreateDbContextAsync())
        {
            var values = await context.Database.SqlQueryRaw<string>("SELECT YearMonth AS Value FROM Periods").ToListAsync();
            values.Should().Equal("2026-01");
        }

        var duplicate = () => CreatePeriodAsync(2026, 1);

        await duplicate.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Period_RequiresAnExistingCompany()
    {
        var orphan = () => _periods.AddAsync(new Period { CompanyId = 999, YearMonth = new YearMonth(2026, 1) });

        await orphan.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Document_PersistsEveryFieldIncludingPreviousStatus()
    {
        var period = await CreatePeriodAsync();
        var document = Create(period.Id, "nota.xml", "abcd");
        document.PreviousStatus = DocumentStatus.Failed;
        document.Status = DocumentStatus.Trashed;
        await _documents.AddAsync(document);

        var found = await _documents.FindAsync(document.Id);

        found.Should().BeEquivalentTo(document);
        found!.UploadedAt.Should().Be(new DateTime(2026, 12, 11, 10, 30, 0));
    }

    [Fact]
    public async Task Document_StoresKindAndStatusAsText()
    {
        var period = await CreatePeriodAsync();
        await _documents.AddAsync(Create(period.Id, "a.xml", "aa", DocumentStatus.Failed));

        await using var context = await _database.ContextFactory.CreateDbContextAsync();
        var values = await context.Database.SqlQueryRaw<string>("SELECT Kind || '/' || Status AS Value FROM Documents").ToListAsync();

        values.Should().Equal("NFe/Failed");
    }

    [Fact]
    public async Task Document_SameHashInTheSamePeriodIsRejectedByTheDatabase()
    {
        var period = await CreatePeriodAsync();
        await _documents.AddAsync(Create(period.Id, "a.xml", "aa"));

        var duplicate = () => _documents.AddAsync(Create(period.Id, "b.xml", "aa"));

        await duplicate.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Document_SameHashInAnotherPeriodIsAllowed()
    {
        var november = await CreatePeriodAsync(2026, 11);
        var december = await CreatePeriodAsync(2026, 12);
        await _documents.AddAsync(Create(november.Id, "a.xml", "aa"));

        await _documents.AddAsync(Create(december.Id, "a.xml", "aa"));

        (await _documents.ListAsync(november.Id, trashedOnly: false)).Should().ContainSingle();
        (await _documents.ListAsync(december.Id, trashedOnly: false)).Should().ContainSingle();
    }

    [Fact]
    public async Task Find_ByHashLooksOnlyInsideThePeriodAndIncludesTrashed()
    {
        var november = await CreatePeriodAsync(2026, 11);
        var december = await CreatePeriodAsync(2026, 12);
        var trashed = Create(november.Id, "a.xml", "aa", DocumentStatus.Trashed);
        await _documents.AddAsync(trashed);

        (await _documents.FindAsync(november.Id, trashed.Sha256Hash))!.Id.Should().Be(trashed.Id);
        (await _documents.FindAsync(december.Id, trashed.Sha256Hash)).Should().BeNull();
        (await _documents.FindAsync(november.Id, "outro".PadRight(64, '0'))).Should().BeNull();
    }

    [Fact]
    public async Task List_SeparatesTrashFromActiveNewestFirst()
    {
        var period = await CreatePeriodAsync();
        await _documents.AddAsync(Create(period.Id, "a.xml", "a1"));
        await _documents.AddAsync(Create(period.Id, "b.xml", "b1"));
        await _documents.AddAsync(Create(period.Id, "c.xml", "c1", DocumentStatus.Trashed));

        (await _documents.ListAsync(period.Id, trashedOnly: false)).Select(document => document.OriginalName).Should().Equal("b.xml", "a.xml");
        (await _documents.ListAsync(period.Id, trashedOnly: true)).Select(document => document.OriginalName).Should().Equal("c.xml");
    }

    [Fact]
    public async Task Update_ChangesStatusAndPreviousStatus()
    {
        var period = await CreatePeriodAsync();
        var document = Create(period.Id, "a.xml", "aa");
        await _documents.AddAsync(document);

        document.PreviousStatus = document.Status;
        document.Status = DocumentStatus.Trashed;
        await _documents.UpdateAsync(document);

        var found = await _documents.FindAsync(document.Id);
        found!.Status.Should().Be(DocumentStatus.Trashed);
        found.PreviousStatus.Should().Be(DocumentStatus.Received);
    }

    [Fact]
    public async Task ServiceOverRealDatabase_MovesNoteAndStatementToAnotherPeriod()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"contabil-move-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);

        try
        {
            var note = Path.Combine(folder, "nota.xml");
            var statement = Path.Combine(folder, "extrato.ofx");
            await File.WriteAllTextAsync(note, InvoiceSamples.Nfe(issuedAt: "2026-10-10T10:00:00-03:00"));
            await File.WriteAllTextAsync(statement, InvoiceSamples.Ofx(("20261005", "-12.00", "A1", "TARIFA"), ("20261006", "-20.00", "A2", "ALUGUEL")));
            var storage = new ContabilDesk.Data.Storage.FileDocumentStorage(Path.Combine(folder, "documents"));
            var invoices = new InvoiceRepository(_database.ContextFactory);
            var issues = new IssueRepository(_database.ContextFactory);
            var statements = new StatementRepository(_database.ContextFactory);
            var journal = new JournalRepository(_database.ContextFactory);
            var invoiceService = new InvoiceService(invoices, issues, _documents, storage, TimeProvider.System);
            var statementService = new StatementService(statements, journal, issues, _documents, storage, TimeProvider.System);
            var service = new DocumentService(_documents, storage, [invoiceService, statementService], new HistoryService(new ProcessingRunRepository(_database.ContextFactory), new PeriodRepository(_database.ContextFactory), new CompanyRepository(_database.ContextFactory), _documents, TimeProvider.System), TimeProvider.System);
            var periodService = new PeriodService(_periods);
            var november = await periodService.EnsureAsync(_company.Id, new YearMonth(2026, 11));
            var october = await periodService.EnsureAsync(_company.Id, new YearMonth(2026, 10));
            await service.ImportAsync(_company, november, [note, statement]);
            (await issues.ListAsync(november.Id)).Should().NotBeEmpty();

            foreach (var document in await service.ListAsync(november.Id, trashedOnly: false))
            {
                var result = await service.MoveAsync(_company, november, october, document.Id);
                result.IsMoved.Should().BeTrue();
            }

            (await service.ListAsync(november.Id, trashedOnly: false)).Should().BeEmpty();
            var moved = await service.ListAsync(october.Id, trashedOnly: false);
            moved.Should().HaveCount(2);
            moved.Should().OnlyContain(document => document.StoredPath.Contains("/2026-10/", StringComparison.Ordinal));
            moved.Should().OnlyContain(document => File.Exists(Path.Combine(folder, "documents", document.StoredPath.Replace('/', Path.DirectorySeparatorChar))));
            Directory.GetFiles(Path.Combine(folder, "documents", "11222333000181", "2026-11")).Should().BeEmpty();
            (await invoiceService.ListAsync(october.Id)).Should().ContainSingle();
            (await statementService.ListAsync(october.Id)).Should().HaveCount(2);
            (await invoiceService.ListAsync(november.Id)).Should().BeEmpty();
            (await statementService.ListAsync(november.Id)).Should().BeEmpty();
            (await issues.ListAsync(november.Id)).Should().BeEmpty();
            (await issues.ListAsync(october.Id)).Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task ServiceOverRealDatabase_ImportsTrashesAndRestores()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"contabil-int-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);

        try
        {
            var file = Path.Combine(folder, "nota.xml");
            await File.WriteAllTextAsync(file, InvoiceSamples.Nfe());
            var storage = new ContabilDesk.Data.Storage.FileDocumentStorage(Path.Combine(folder, "documents"));
            var service = new DocumentService(_documents, storage, [new InvoiceService(new InvoiceRepository(_database.ContextFactory), new IssueRepository(_database.ContextFactory), _documents, storage, TimeProvider.System)], new HistoryService(new ProcessingRunRepository(_database.ContextFactory), new PeriodRepository(_database.ContextFactory), new CompanyRepository(_database.ContextFactory), _documents, TimeProvider.System), TimeProvider.System);
            var period = await new PeriodService(_periods).EnsureAsync(_company.Id, new YearMonth(2026, 11));

            var first = await service.ImportAsync(_company, period, [file]);
            var second = await service.ImportAsync(_company, period, [file]);

            first.Single().Outcome.Should().Be(DocumentImportOutcome.Added);
            second.Single().Outcome.Should().Be(DocumentImportOutcome.Duplicate);
            var stored = (await service.ListAsync(period.Id, trashedOnly: false)).Single();
            stored.Kind.Should().Be(DocumentKind.NFe);
            File.Exists(Path.Combine(folder, "documents", stored.StoredPath.Replace('/', Path.DirectorySeparatorChar))).Should().BeTrue();

            await service.TrashAsync(stored.Id);
            (await service.ListAsync(period.Id, trashedOnly: false)).Should().BeEmpty();
            await service.RestoreAsync(stored.Id);
            (await service.ListAsync(period.Id, trashedOnly: false)).Should().ContainSingle().Which.Status.Should().Be(DocumentStatus.Validated);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
