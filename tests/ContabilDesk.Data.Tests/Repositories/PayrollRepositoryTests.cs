using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;
using ContabilDesk.Data.Repositories;

namespace ContabilDesk.Data.Tests.Repositories;

public class PayrollRepositoryTests : IAsyncLifetime
{
    private TestDatabase _database = null!;
    private PayrollRepository _repository = null!;
    private Period _period = null!;
    private Document _document = null!;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        _repository = new PayrollRepository(_database.ContextFactory);
        var company = new Company { Cnpj = "11222333000181", LegalName = "Padaria", TaxRegime = TaxRegime.LucroReal };
        await new CompanyRepository(_database.ContextFactory).AddAsync(company);
        _period = new Period { CompanyId = company.Id, YearMonth = new YearMonth(2026, 11), Status = PeriodStatus.Open };
        await new PeriodRepository(_database.ContextFactory).AddAsync(_period);
        _document = new Document { PeriodId = _period.Id, OriginalName = "folha.xlsx", StoredPath = "x", Sha256Hash = "h".PadRight(64, '0'), Kind = DocumentKind.Payroll, Status = DocumentStatus.Validated, Message = string.Empty };
        await new DocumentRepository(_database.ContextFactory).AddAsync(_document);
    }

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private PayrollRecord Record(string name) => new()
    {
        DocumentId = _document.Id,
        PeriodId = _period.Id,
        EmployeeName = name,
        Salary = 3000.55m,
        Overtime50Hours = 7.5m,
        Dependents = 2,
        GrossPay = 3153.99m,
        Inss = 268.31m,
        UsesSimplifiedDiscount = true,
        NetPay = -0.01m,
        TableValidity = "01/2026 a 12/2026",
        IsOutsideValidity = true
    };

    [Fact]
    public async Task Replace_PersistsEveryField()
    {
        var record = Record("Ana");

        await _repository.ReplaceAsync(_document.Id, [record]);

        (await _repository.ListAsync(_period.Id)).Should().ContainSingle().Which.Should().BeEquivalentTo(record);
    }

    [Fact]
    public async Task Replace_SwapsOnlyTheRowsOfTheDocument()
    {
        var stored = Record("Ana");
        await _repository.ReplaceAsync(_document.Id, [stored]);

        await _repository.ReplaceAsync(_document.Id, [stored, Record("Bia")]);

        (await _repository.ListAsync(_period.Id)).Select(record => record.EmployeeName).Should().Equal("Ana", "Bia");
        await _repository.ReplaceAsync(_document.Id, []);
        (await _repository.ListAsync(_period.Id)).Should().BeEmpty();
    }
}
