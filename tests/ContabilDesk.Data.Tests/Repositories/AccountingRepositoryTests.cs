using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;
using ContabilDesk.Data.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Tests.Repositories;

public class AccountingRepositoryTests : IAsyncLifetime
{
    private TestDatabase _database = null!;
    private StatementRepository _statements = null!;
    private JournalRepository _journal = null!;
    private IssueRepository _issues = null!;
    private Period _period = null!;
    private Document _document = null!;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        _statements = new StatementRepository(_database.ContextFactory);
        _journal = new JournalRepository(_database.ContextFactory);
        _issues = new IssueRepository(_database.ContextFactory);
        var company = new Company { Cnpj = "11222333000181", LegalName = "Padaria", TaxRegime = TaxRegime.LucroReal };
        await new CompanyRepository(_database.ContextFactory).AddAsync(company);
        _period = new Period { CompanyId = company.Id, YearMonth = new YearMonth(2026, 11), Status = PeriodStatus.Open };
        await new PeriodRepository(_database.ContextFactory).AddAsync(_period);
        _document = new Document { PeriodId = _period.Id, OriginalName = "e.ofx", StoredPath = "x", Sha256Hash = "h".PadRight(64, '0'), Kind = DocumentKind.Ofx, Status = DocumentStatus.Validated, Message = string.Empty };
        await new DocumentRepository(_database.ContextFactory).AddAsync(_document);
    }

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private StatementEntry Entry(string description, DateTime date, decimal amount = 10m) => new()
    {
        DocumentId = _document.Id,
        PeriodId = _period.Id,
        Date = date,
        Description = description,
        Amount = amount,
        Kind = StatementEntryKind.Debit,
        ExternalId = "F1",
        Source = StatementSource.Ofx,
        Classification = StatementClassification.None,
        Category = string.Empty,
        AccountCode = string.Empty
    };

    [Fact]
    public async Task Ledger_FindsAccountCodesUsedByTheStatementAndTheJournal()
    {
        var ledger = new LedgerRepository(_database.ContextFactory);
        var classified = Entry("A", new DateTime(2026, 11, 2));
        classified.AccountCode = "4.1";
        await _statements.AddRangeAsync([classified]);
        await using (var context = await _database.ContextFactory.CreateDbContextAsync())
        {
            context.JournalEntries.Add(new JournalEntry { PeriodId = _period.Id, Date = new DateTime(2026, 11, 2), DebitAccount = "1.1", CreditAccount = "2.1", Amount = 1m, Description = "A", Note = string.Empty });
            await context.SaveChangesAsync();
        }

        (await ledger.HasEntriesAsync("4.1")).Should().BeTrue();
        (await ledger.HasEntriesAsync("1.1")).Should().BeTrue();
        (await ledger.HasEntriesAsync("2.1")).Should().BeTrue();
        (await ledger.HasEntriesAsync("9.9")).Should().BeFalse();
    }

    [Fact]
    public async Task Statement_PersistsEveryFieldAndListsByDate()
    {
        await _statements.AddRangeAsync([Entry("B", new DateTime(2026, 11, 20), 1234.56m), Entry("A", new DateTime(2026, 11, 2))]);

        var list = await _statements.ListAsync(_period.Id);

        list.Select(entry => entry.Description).Should().Equal("A", "B");
        list[1].Amount.Should().Be(1234.56m);
        list[1].Date.Should().Be(new DateTime(2026, 11, 20));
        list[1].Kind.Should().Be(StatementEntryKind.Debit);
        list[1].Source.Should().Be(StatementSource.Ofx);
        (await _statements.ListAsync(_period.Id + 1)).Should().BeEmpty();
    }

    [Fact]
    public async Task Statement_UpdateSavesClassification()
    {
        await _statements.AddRangeAsync([Entry("A", new DateTime(2026, 11, 2))]);
        var entry = (await _statements.ListAsync(_period.Id)).Single();

        entry.Classification = StatementClassification.Rule;
        entry.Category = "TARIFA";
        entry.AccountCode = "4.2.1.01";
        await _statements.UpdateRangeAsync([entry]);

        (await _statements.ListAsync(_period.Id)).Single().Should().BeEquivalentTo(entry);
    }

    [Fact]
    public async Task Statement_RemoveRangeDeletesOnlyTheGivenEntries()
    {
        await _statements.AddRangeAsync([Entry("A", new DateTime(2026, 11, 2)), Entry("B", new DateTime(2026, 11, 3)), Entry("C", new DateTime(2026, 11, 4))]);
        var all = await _statements.ListAsync(_period.Id);

        await _statements.RemoveRangeAsync([all[0].Id, all[2].Id]);
        await _statements.RemoveRangeAsync([]);

        (await _statements.ListAsync(_period.Id)).Select(entry => entry.Description).Should().Equal("B");
    }

    [Fact]
    public async Task Journal_RemoveRangeDeletesOnlyTheGivenEntries()
    {
        await _journal.AddRangeAsync(
        [
            new JournalEntry { PeriodId = _period.Id, Date = new DateTime(2026, 11, 1), DebitAccount = "1", CreditAccount = "2", Amount = 1m, Description = "um", Note = string.Empty },
            new JournalEntry { PeriodId = _period.Id, Date = new DateTime(2026, 11, 2), DebitAccount = "1", CreditAccount = "2", Amount = 1m, Description = "dois", IsReviewed = true, Note = string.Empty }
        ]);
        var all = await _journal.ListAsync(_period.Id);

        await _journal.RemoveRangeAsync([all[0].Id]);
        await _journal.RemoveRangeAsync([]);

        (await _journal.ListAsync(_period.Id)).Select(entry => entry.Description).Should().Equal("dois");
    }

    [Fact]
    public async Task Statement_EmptyBatchesAreNoOps()
    {
        await _statements.AddRangeAsync([]);
        await _statements.UpdateRangeAsync([]);
        await _journal.AddRangeAsync([]);

        (await _statements.ListAsync(_period.Id)).Should().BeEmpty();
    }

    [Fact]
    public async Task Statement_StoresEnumsAsText()
    {
        await _statements.AddRangeAsync([Entry("A", new DateTime(2026, 11, 2))]);

        await using var context = await _database.ContextFactory.CreateDbContextAsync();
        var values = await context.Database.SqlQueryRaw<string>("SELECT Kind || '/' || Source || '/' || Classification AS Value FROM StatementEntries").ToListAsync();

        values.Should().Equal("Debit/Ofx/None");
    }

    [Fact]
    public async Task Journal_PersistsListsFindsAndUpdates()
    {
        await _journal.AddRangeAsync(
        [
            new JournalEntry { PeriodId = _period.Id, Date = new DateTime(2026, 11, 9), DebitAccount = "1", CreditAccount = "2", Amount = 99.90m, Description = "B", Note = string.Empty },
            new JournalEntry { PeriodId = _period.Id, Date = new DateTime(2026, 11, 3), DebitAccount = "1", CreditAccount = "2", Amount = 10m, Description = "A", Note = string.Empty }
        ]);

        var list = await _journal.ListAsync(_period.Id);
        list.Select(entry => entry.Description).Should().Equal("A", "B");
        var entry = (await _journal.FindAsync(list[1].Id))!;
        entry.Amount.Should().Be(99.90m);

        entry.IsReviewed = true;
        entry.Note = "ok";
        await _journal.UpdateAsync(entry);

        (await _journal.FindAsync(entry.Id))!.Should().BeEquivalentTo(entry);
        (await _journal.FindAsync(999)).Should().BeNull();
    }

    [Fact]
    public async Task Journal_RemoveSuggestedKeepsReviewedAndManualEntries()
    {
        await _journal.AddRangeAsync(
        [
            new JournalEntry { PeriodId = _period.Id, Date = new DateTime(2026, 11, 1), DebitAccount = "1", CreditAccount = "2", Amount = 1m, Description = "sugerido", Note = string.Empty },
            new JournalEntry { PeriodId = _period.Id, Date = new DateTime(2026, 11, 2), DebitAccount = "1", CreditAccount = "2", Amount = 1m, Description = "revisado", IsReviewed = true, Note = string.Empty },
            new JournalEntry { PeriodId = _period.Id, Date = new DateTime(2026, 11, 3), DebitAccount = "1", CreditAccount = "2", Amount = 1m, Description = "manual", IsSuggested = false, Note = string.Empty }
        ]);

        await _journal.RemoveSuggestedAsync(_period.Id);

        (await _journal.ListAsync(_period.Id)).Select(entry => entry.Description).Should().Equal("revisado", "manual");
    }

    [Fact]
    public async Task Journal_LinkToStatementIsClearedWhenTheStatementIsMissing()
    {
        var orphan = () => _journal.AddRangeAsync([new JournalEntry { PeriodId = _period.Id, StatementEntryId = 999, DebitAccount = "1", CreditAccount = "2", Description = "x", Note = string.Empty }]);

        await orphan.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Issues_RemoveOpenDeletesOnlyUnreviewedOfThatCodeAndPeriod()
    {
        await _issues.AddAsync(new Issue { PeriodId = _period.Id, Code = "Unclassified", Description = "aberta", Note = string.Empty });
        await _issues.AddAsync(new Issue { PeriodId = _period.Id, Code = "Unclassified", Description = "revisada", IsReviewed = true, Note = string.Empty });
        await _issues.AddAsync(new Issue { PeriodId = _period.Id, Code = "Other", Description = "outro", Note = string.Empty });

        await _issues.RemoveOpenAsync(_period.Id, "Unclassified");

        (await _issues.ListAsync(_period.Id)).Select(issue => issue.Description).Should().BeEquivalentTo("revisada", "outro");
    }

    [Fact]
    public async Task Issues_KeepNotedOnesAndStoreChanges()
    {
        var statement = Entry("COMPRA", new DateTime(2026, 11, 5));
        await _statements.AddRangeAsync([statement]);
        Issue Make(string description) => new() { PeriodId = _period.Id, Area = IssueArea.Accounting, Severity = IssueSeverity.Medium, Code = "Unclassified", Description = description, DocumentId = _document.Id, StatementEntryId = statement.Id, CreatedAt = new DateTime(2026, 12, 1) };
        var noted = Make("com observação");
        var open = Make("aberta");
        await _issues.AddAsync(noted);
        await _issues.AddAsync(open);
        noted.Note = "falar com o cliente";
        await _issues.UpdateAsync(noted);

        await _issues.RemoveOpenAsync(_period.Id, "Unclassified");
        await _issues.RemoveOpenByDocumentAsync(_document.Id);

        (await _issues.FindAsync(noted.Id))!.Note.Should().Be("falar com o cliente");
        (await _issues.FindAsync(noted.Id))!.StatementEntryId.Should().Be(statement.Id);
        (await _issues.FindAsync(open.Id)).Should().BeNull();
        await _issues.RemoveRangeAsync([noted.Id]);
        (await _issues.ListAsync(_period.Id)).Should().BeEmpty();
    }

    [Fact]
    public async Task Company_StoresItsBankAccountAndCountsAsUse()
    {
        var companies = new CompanyRepository(_database.ContextFactory);
        var ledger = new LedgerRepository(_database.ContextFactory);
        var company = (await companies.ListAsync()).Single();
        company.BankAccountCode = "1.1.1.03";

        await companies.UpdateAsync(company);

        (await companies.FindAsync(company.Id))!.BankAccountCode.Should().Be("1.1.1.03");
        (await ledger.HasEntriesAsync("1.1.1.03")).Should().BeTrue();
        (await ledger.CountCompaniesAsync("1.1.1.03")).Should().Be(1);
        (await ledger.CountCompaniesAsync("1.1.1.02")).Should().Be(0);
    }
}
