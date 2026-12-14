using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;
using ContabilDesk.Data.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Tests.Repositories;

public class InvoiceRepositoryTests : IAsyncLifetime
{
    private TestDatabase _database = null!;
    private InvoiceRepository _invoices = null!;
    private IssueRepository _issues = null!;
    private DocumentRepository _documents = null!;
    private Company _company = null!;
    private Period _period = null!;
    private int _hashCounter;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        _invoices = new InvoiceRepository(_database.ContextFactory);
        _issues = new IssueRepository(_database.ContextFactory);
        _documents = new DocumentRepository(_database.ContextFactory);
        _company = new Company { Cnpj = "11222333000181", LegalName = "Padaria", TaxRegime = TaxRegime.LucroReal };
        await new CompanyRepository(_database.ContextFactory).AddAsync(_company);
        _period = new Period { CompanyId = _company.Id, YearMonth = new YearMonth(2026, 11), Status = PeriodStatus.Open };
        await new PeriodRepository(_database.ContextFactory).AddAsync(_period);
    }

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private async Task<Document> AddDocumentAsync()
    {
        var document = new Document
        {
            PeriodId = _period.Id,
            OriginalName = "nota.xml",
            StoredPath = "x",
            Sha256Hash = (++_hashCounter).ToString().PadRight(64, '0'),
            Kind = DocumentKind.NFe,
            Status = DocumentStatus.Validated,
            Message = string.Empty
        };
        await _documents.AddAsync(document);
        return document;
    }

    [Fact]
    public async Task Move_ChangesThePeriodOfTheInvoicesOfTheDocumentOnly()
    {
        var target = new Period { CompanyId = _company.Id, YearMonth = new YearMonth(2026, 10), Status = PeriodStatus.Open };
        await new PeriodRepository(_database.ContextFactory).AddAsync(target);
        var moving = await AddInvoiceAsync("A".PadRight(44, '1'));
        await AddInvoiceAsync("B".PadRight(44, '2'), "2");

        await _invoices.MoveAsync(moving.DocumentId, target.Id);

        (await _invoices.ListAsync(target.Id)).Should().ContainSingle().Which.DocumentId.Should().Be(moving.DocumentId);
        (await _invoices.ListAsync(_period.Id)).Should().ContainSingle();
        (await _invoices.ListAsync(target.Id)).Single().Items.Should().NotBeEmpty();
    }

    [Fact]
    public async Task RemoveOpenByDocument_DeletesOnlyUnreviewedIssuesOfThatDocument()
    {
        var first = await AddDocumentAsync();
        var second = await AddDocumentAsync();
        await _issues.AddAsync(new Issue { PeriodId = _period.Id, DocumentId = first.Id, Code = "A", Description = "aberta", Note = string.Empty });
        await _issues.AddAsync(new Issue { PeriodId = _period.Id, DocumentId = first.Id, Code = "B", Description = "revisada", IsReviewed = true, Note = string.Empty });
        await _issues.AddAsync(new Issue { PeriodId = _period.Id, DocumentId = second.Id, Code = "A", Description = "outro", Note = string.Empty });

        await _issues.RemoveOpenByDocumentAsync(first.Id);

        (await _issues.ListAsync(_period.Id)).Select(issue => issue.Description).Should().BeEquivalentTo("revisada", "outro");
    }

    private async Task<Invoice> AddInvoiceAsync(string key, string number = "1", DateTime? issuedAt = null)
    {
        var document = await AddDocumentAsync();
        var invoice = new Invoice
        {
            DocumentId = document.Id,
            CompanyId = _company.Id,
            PeriodId = _period.Id,
            Kind = DocumentKind.NFe,
            AccessKey = key,
            Number = number,
            Series = "1",
            IssuedAt = issuedAt ?? new DateTime(2026, 11, 10, 10, 30, 0),
            IssuerCnpj = _company.Cnpj,
            IssuerName = "Padaria",
            RecipientCnpj = "90000101000155",
            RecipientName = "Cliente",
            TotalAmount = 1234.56m,
            Icms = 100.10m,
            Pis = 1.23m,
            Cofins = 4.56m,
            Iss = 7.89m,
            Ibs = 0.12m,
            Cbs = 0.34m,
            IsIssRetained = true,
            Direction = InvoiceDirection.Outgoing,
            Items =
            [
                new InvoiceItem { Order = 1, Description = "Pao", Quantity = 10.5m, UnitPrice = 2.1234567891m, TotalAmount = 22.30m, Ncm = "19059090", Cfop = "5102" },
                new InvoiceItem { Order = 2, Description = "Bolo", Quantity = 1m, UnitPrice = 50m, TotalAmount = 50m, Ncm = "19059090", Cfop = "5102" }
            ]
        };
        await _invoices.AddAsync(invoice);
        return invoice;
    }

    [Fact]
    public async Task Invoice_PersistsEveryFieldAndItsItems()
    {
        var invoice = await AddInvoiceAsync("K1");

        var found = await _invoices.FindAsync(_company.Id, "K1");

        found.Should().BeEquivalentTo(invoice);
        found!.Items.Should().HaveCount(2);
        found.Items[0].UnitPrice.Should().Be(2.1234567891m);
        found.TotalAmount.Should().Be(1234.56m);
    }

    [Fact]
    public async Task Invoice_AccessKeyIsUniquePerCompany()
    {
        await AddInvoiceAsync("K1");

        var duplicate = () => AddInvoiceAsync("K1");

        await duplicate.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Find_UnknownKeyOrOtherCompanyIsNull()
    {
        await AddInvoiceAsync("K1");

        (await _invoices.FindAsync(_company.Id, "K2")).Should().BeNull();
        (await _invoices.FindAsync(_company.Id + 1, "K1")).Should().BeNull();
    }

    [Fact]
    public async Task List_ReturnsTheNewestIssuedFirstWithItems()
    {
        await AddInvoiceAsync("K1", "1", new DateTime(2026, 11, 5));
        await AddInvoiceAsync("K2", "2", new DateTime(2026, 11, 20));
        await AddInvoiceAsync("K3", "3", new DateTime(2026, 11, 10));

        var list = await _invoices.ListAsync(_period.Id);

        list.Select(invoice => invoice.Number).Should().Equal("2", "3", "1");
        list.Should().OnlyContain(invoice => invoice.Items.Count == 2);
        (await _invoices.ListAsync(_period.Id + 1)).Should().BeEmpty();
    }

    [Fact]
    public async Task Invoice_StoresEnumsAsText()
    {
        await AddInvoiceAsync("K1");

        await using var context = await _database.ContextFactory.CreateDbContextAsync();
        var values = await context.Database.SqlQueryRaw<string>("SELECT Kind || '/' || Direction AS Value FROM Invoices").ToListAsync();

        values.Should().Equal("NFe/Outgoing");
    }

    [Fact]
    public async Task Issue_PersistsAndListsNewestFirstPerPeriod()
    {
        var document = await AddDocumentAsync();
        var first = new Issue { PeriodId = _period.Id, Area = IssueArea.Fiscal, Severity = IssueSeverity.Medium, Code = "A", Description = "primeira", DocumentId = document.Id, Note = string.Empty, CreatedAt = new DateTime(2026, 12, 11, 10, 0, 0) };
        await _issues.AddAsync(first);
        await _issues.AddAsync(new Issue { PeriodId = _period.Id, Area = IssueArea.Fiscal, Severity = IssueSeverity.Low, Code = "B", Description = "segunda", Note = string.Empty });

        var list = await _issues.ListAsync(_period.Id);

        list.Select(issue => issue.Description).Should().Equal("segunda", "primeira");
        list[1].Should().BeEquivalentTo(first);
        list[0].DocumentId.Should().BeNull();
        (await _issues.ListAsync(_period.Id + 1)).Should().BeEmpty();
    }

    [Fact]
    public async Task Issue_RequiresAnExistingPeriod()
    {
        var orphan = () => _issues.AddAsync(new Issue { PeriodId = 999, Code = "A", Description = "x" });

        await orphan.Should().ThrowAsync<DbUpdateException>();
    }
}
