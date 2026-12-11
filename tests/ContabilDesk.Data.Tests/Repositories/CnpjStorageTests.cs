using AwesomeAssertions;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;
using ContabilDesk.Data.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Tests.Repositories;

public class CnpjStorageTests : IAsyncLifetime
{
    private TestDatabase _database = null!;
    private CompanyService _service = null!;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        _service = new CompanyService(new CompanyRepository(_database.ContextFactory));
    }

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private async Task<List<string>> StoredCnpjsAsync()
    {
        await using var context = await _database.ContextFactory.CreateDbContextAsync();
        return await context.Database.SqlQueryRaw<string>("SELECT Cnpj AS Value FROM Companies ORDER BY Id").ToListAsync();
    }

    private Task<SaveResult> SaveAsync(string maskedCnpj, string name) =>
        _service.SaveAsync(new Company { Cnpj = maskedCnpj, LegalName = name, TaxRegime = TaxRegime.LucroReal });

    [Fact]
    public async Task Save_StoresOnlyTheValueWithoutMaskInTheDatabaseColumn()
    {
        await SaveAsync("11.222.333/0001-81", "Padaria");
        await SaveAsync("12.abc.345/01de-35", "Metalúrgica");

        (await StoredCnpjsAsync()).Should().Equal("11222333000181", "12ABC34501DE35");
    }

    [Theory]
    [InlineData("11.222.333/0001-81")]
    [InlineData("11222333000181")]
    [InlineData("222.333")]
    [InlineData("0001-81")]
    [InlineData("11222")]
    public async Task Search_FindsByCnpjWithOrWithoutMask(string search)
    {
        await SaveAsync("11.222.333/0001-81", "Padaria");
        await SaveAsync("12.ABC.345/01DE-35", "Metalúrgica");

        var result = await _service.ListAsync(new CompanyFilter(Search: search));

        result.Should().ContainSingle().Which.LegalName.Should().Be("Padaria");
    }

    [Theory]
    [InlineData("12.abc.345/01de-35")]
    [InlineData("12ABC34501DE35")]
    [InlineData("abc.345")]
    public async Task Search_FindsAlphanumericCnpjIgnoringCaseAndMask(string search)
    {
        await SaveAsync("11.222.333/0001-81", "Padaria");
        await SaveAsync("12.ABC.345/01DE-35", "Metalúrgica");

        var result = await _service.ListAsync(new CompanyFilter(Search: search));

        result.Should().ContainSingle().Which.LegalName.Should().Be("Metalúrgica");
    }

    [Fact]
    public async Task Save_RejectsDuplicateEvenWhenTypedWithDifferentMask()
    {
        await SaveAsync("11.222.333/0001-81", "Padaria");

        var result = await SaveAsync("11222333000181", "Outra");

        result.IsSuccess.Should().BeFalse();
        (await StoredCnpjsAsync()).Should().ContainSingle();
    }
}
