using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;
using ContabilDesk.Data.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Tests.Repositories;

public sealed class HistoryObligationRepositoryTests
{
    private static async Task<(TestDatabase Database, Period Period)> CreateAsync()
    {
        var database = await TestDatabase.CreateAsync();
        var companies = new CompanyRepository(database.ContextFactory);
        var company = new Company { Cnpj = "11222333000181", LegalName = "Padaria", TaxRegime = TaxRegime.SimplesNacional };
        await companies.AddAsync(company);
        var period = new Period { CompanyId = company.Id, YearMonth = new YearMonth(2026, 11) };
        await new PeriodRepository(database.ContextFactory).AddAsync(period);

        return (database, period);
    }

    [Fact]
    public async Task ProcessingRuns_AreSavedWithTextEnumsAndListedNewestFirst()
    {
        var (database, period) = await CreateAsync();
        await using var _ = database;
        var repository = new ProcessingRunRepository(database.ContextFactory);
        var executedAt = new DateTime(2026, 12, 11, 10, 0, 0);

        await repository.AddAsync(new ProcessingRun { PeriodId = period.Id, Kind = RunKind.Import, Origin = RunOrigin.User, ExecutedAt = executedAt, IsSuccess = true, Message = "primeiro" });
        await repository.AddAsync(new ProcessingRun { PeriodId = period.Id, Kind = RunKind.ReviewExport, Origin = RunOrigin.Agent, ExecutedAt = executedAt, DurationMilliseconds = 42, Message = "segundo" });

        var listed = await repository.ListAsync(1);

        var run = listed.Should().ContainSingle().Subject;
        (run.Message, run.Kind, run.Origin, run.DurationMilliseconds, run.IsSuccess).Should().Be(("segundo", RunKind.ReviewExport, RunOrigin.Agent, 42L, false));
        await using var context = await database.ContextFactory.CreateDbContextAsync();
        (await context.Database.SqlQueryRaw<string>("SELECT Origin AS Value FROM ProcessingRuns ORDER BY Id").ToListAsync()).Should().Equal("User", "Agent");
    }

    [Fact]
    public async Task ObligationDeliveries_AreAddedUpdatedAndUniquePerPeriodAndCode()
    {
        var (database, period) = await CreateAsync();
        await using var _ = database;
        var repository = new ObligationRepository(database.ContextFactory);
        var delivery = new ObligationDelivery { PeriodId = period.Id, Code = "pgdas-d", Name = "PGDAS-D", Area = IssueArea.Fiscal };

        await repository.SaveAsync(delivery);
        var stored = (await repository.ListAsync(period.Id)).Single();
        stored.Status = ObligationStatus.Delivered;
        stored.DeliveredAt = new DateTime(2026, 12, 10);
        stored.ReceiptName = "das.pdf";
        stored.ReceiptPath = "11222333000181/2026-11/abc_das.pdf";
        stored.Note = "pago";
        await repository.SaveAsync(stored);
        var updated = (await repository.ListAsync(period.Id)).Should().ContainSingle().Subject;
        var repeated = () => repository.SaveAsync(new ObligationDelivery { PeriodId = period.Id, Code = "pgdas-d", Name = "PGDAS-D" });

        updated.Should().BeEquivalentTo(stored);
        await repeated.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task TrashedDocumentsAndPeriods_AreListedAcrossCompanies()
    {
        var (database, period) = await CreateAsync();
        await using var _ = database;
        var documents = new DocumentRepository(database.ContextFactory);

        await documents.AddAsync(new Document { PeriodId = period.Id, OriginalName = "a.xml", StoredPath = "a", Sha256Hash = "1", Status = DocumentStatus.Trashed });
        await documents.AddAsync(new Document { PeriodId = period.Id, OriginalName = "b.xml", StoredPath = "b", Sha256Hash = "2", Status = DocumentStatus.Received });

        (await documents.ListTrashedAsync()).Select(document => document.OriginalName).Should().Equal("a.xml");
        (await new PeriodRepository(database.ContextFactory).ListAsync()).Select(item => item.YearMonth).Should().Equal(new YearMonth(2026, 11));
    }
}
