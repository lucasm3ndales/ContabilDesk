using AwesomeAssertions;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;
using ContabilDesk.Data.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Tests.Repositories;

public class CompanyRepositoryTests : IAsyncLifetime
{
    private TestDatabase _database = null!;
    private CompanyRepository _repository = null!;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        _repository = new CompanyRepository(_database.ContextFactory);
    }

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private static Company NewCompany(string cnpj = "11222333000181") => new()
    {
        Cnpj = cnpj,
        LegalName = "Padaria Pão Quente Ltda",
        TaxRegime = TaxRegime.SimplesNacional,
        Annex = SimplesAnnex.III,
        Rbt12 = 1234567.89m
    };

    [Fact]
    public async Task Add_AssignsIdAndKeepsValues()
    {
        var company = NewCompany();

        await _repository.AddAsync(company);
        var stored = await _repository.FindAsync(company.Id);

        company.Id.Should().BePositive();
        stored.Should().NotBeNull();
        stored!.Cnpj.Should().Be("11222333000181");
        stored.LegalName.Should().Be("Padaria Pão Quente Ltda");
        stored.TaxRegime.Should().Be(TaxRegime.SimplesNacional);
        stored.Annex.Should().Be(SimplesAnnex.III);
        stored.Rbt12.Should().Be(1234567.89m);
        stored.PresumedProfitRate.Should().BeNull();
        stored.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Add_KeepsAlphanumericCnpjAndPresumedRate()
    {
        var company = new Company { Cnpj = "12ABC34501DE35", LegalName = "Serviços", TaxRegime = TaxRegime.LucroPresumido, PresumedProfitRate = 32m };

        await _repository.AddAsync(company);
        var stored = await _repository.FindAsync(company.Id);

        stored!.Cnpj.Should().Be("12ABC34501DE35");
        stored.PresumedProfitRate.Should().Be(32m);
    }

    [Fact]
    public async Task Add_RejectsDuplicatedCnpj()
    {
        await _repository.AddAsync(NewCompany());

        var action = () => _repository.AddAsync(NewCompany());

        await action.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Update_PersistsChanges()
    {
        var company = NewCompany();
        await _repository.AddAsync(company);
        var edited = (await _repository.FindAsync(company.Id))!;
        edited.LegalName = "Novo Nome";
        edited.IsActive = false;

        await _repository.UpdateAsync(edited);
        var stored = await _repository.FindAsync(company.Id);

        stored!.LegalName.Should().Be("Novo Nome");
        stored.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Exists_IgnoresGivenCompany()
    {
        var company = NewCompany();
        await _repository.AddAsync(company);

        (await _repository.FindAsync("11222333000181"))!.Id.Should().Be(company.Id);
        (await _repository.FindAsync("12ABC34501DE35")).Should().BeNull();
    }

    [Fact]
    public async Task Find_ReturnsNullWhenMissing()
    {
        (await _repository.FindAsync(999)).Should().BeNull();
    }

    [Fact]
    public async Task Service_SavesAndListsThroughRepository()
    {
        var service = new CompanyService(_repository);

        var result = await service.SaveAsync(new Company { Cnpj = "11.222.333/0001-81", LegalName = "Padaria", TaxRegime = TaxRegime.LucroReal });
        var listed = await service.ListAsync(new CompanyFilter(Search: "222333"));

        result.IsSuccess.Should().BeTrue();
        listed.Should().ContainSingle().Which.Cnpj.Should().Be("11222333000181");
    }
}
