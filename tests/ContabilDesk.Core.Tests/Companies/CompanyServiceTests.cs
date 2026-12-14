using AwesomeAssertions;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Companies;

public class CompanyServiceTests
{
    private const string ValidCnpj = "11.222.333/0001-81";
    private const string OtherValidCnpj = "12.ABC.345/01DE-35";

    private readonly FakeCompanyRepository _repository = new();
    private readonly CompanyService _service;

    public CompanyServiceTests()
    {
        _service = new CompanyService(_repository);
    }

    private static Company NewCompany(string cnpj = ValidCnpj, string name = "Padaria Pão Quente Ltda", TaxRegime regime = TaxRegime.SimplesNacional) =>
        new() { Cnpj = cnpj, LegalName = name, TaxRegime = regime };

    [Fact]
    public async Task Save_StoresNormalizedCnpj()
    {
        var result = await _service.SaveAsync(NewCompany());

        result.IsSuccess.Should().BeTrue();
        _repository.Stored.Single().Cnpj.Should().Be("11222333000181");
    }

    [Fact]
    public async Task Save_RequiresCnpj()
    {
        var result = await _service.SaveAsync(NewCompany(cnpj: ""));

        result.Errors.Should().ContainSingle(error => error.Field == nameof(Company.Cnpj));
        _repository.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Save_RejectsInvalidCnpj()
    {
        var result = await _service.SaveAsync(NewCompany(cnpj: "11.222.333/0001-82"));

        result.Errors.Should().ContainSingle(error => error.Field == nameof(Company.Cnpj) && error.Message.Contains("inválido"));
    }

    [Fact]
    public async Task Save_RequiresLegalName()
    {
        var result = await _service.SaveAsync(NewCompany(name: "   "));

        result.Errors.Should().ContainSingle(error => error.Field == nameof(Company.LegalName));
    }

    [Fact]
    public async Task Save_RejectsLongLegalName()
    {
        var result = await _service.SaveAsync(NewCompany(name: new string('A', CompanyService.LegalNameMaxLength + 1)));

        result.Errors.Should().ContainSingle(error => error.Field == nameof(Company.LegalName));
    }

    [Fact]
    public async Task Save_RejectsUndefinedRegime()
    {
        var result = await _service.SaveAsync(NewCompany(regime: (TaxRegime)99));

        result.Errors.Should().ContainSingle(error => error.Field == nameof(Company.TaxRegime));
    }

    [Fact]
    public async Task Save_RejectsDuplicatedCnpj()
    {
        await _service.SaveAsync(NewCompany());

        var result = await _service.SaveAsync(NewCompany(cnpj: "11222333000181", name: "Outra"));

        result.Errors.Should().ContainSingle(error => error.Field == nameof(Company.Cnpj) && error.Message.Contains("Já existe"));
        _repository.Stored.Should().HaveCount(1);
    }

    [Fact]
    public async Task Save_AllowsEditingCompanyWithItsOwnCnpj()
    {
        await _service.SaveAsync(NewCompany());
        var stored = (await _repository.ListAsync()).Single();
        stored.LegalName = "Novo Nome";

        var result = await _service.SaveAsync(stored);

        result.IsSuccess.Should().BeTrue();
        _repository.Stored.Single().LegalName.Should().Be("Novo Nome");
    }

    [Fact]
    public async Task Save_ValidatesRanges()
    {
        var company = NewCompany(regime: TaxRegime.LucroPresumido);
        company.PresumedProfitRate = 120;

        var result = await _service.SaveAsync(company);

        result.Errors.Should().ContainSingle(error => error.Field == nameof(Company.PresumedProfitRate));
    }

    [Fact]
    public async Task Save_RejectsNegativeRbt12()
    {
        var company = NewCompany();
        company.Rbt12 = -1;

        var result = await _service.SaveAsync(company);

        result.Errors.Should().ContainSingle(error => error.Field == nameof(Company.Rbt12));
    }

    [Fact]
    public async Task Save_ClearsFieldsThatDoNotApplyToRegime()
    {
        var company = NewCompany(regime: TaxRegime.LucroReal);
        company.Annex = SimplesAnnex.III;
        company.Rbt12 = 100000m;
        company.PresumedProfitRate = 8m;

        await _service.SaveAsync(company);

        var stored = _repository.Stored.Single();
        stored.Annex.Should().BeNull();
        stored.Rbt12.Should().BeNull();
        stored.PresumedProfitRate.Should().BeNull();
    }

    [Fact]
    public async Task Save_KeepsSimplesFields()
    {
        var company = NewCompany();
        company.Annex = SimplesAnnex.III;
        company.Rbt12 = 250000.50m;

        await _service.SaveAsync(company);

        var stored = _repository.Stored.Single();
        stored.Annex.Should().Be(SimplesAnnex.III);
        stored.Rbt12.Should().Be(250000.50m);
    }

    [Fact]
    public async Task List_ShowsActiveByDefaultAndOnlyInactiveWhenAsked()
    {
        await _service.SaveAsync(NewCompany());
        await _service.SaveAsync(NewCompany(cnpj: OtherValidCnpj, name: "Metalúrgica"));
        var inactive = (await _repository.ListAsync()).First(company => company.LegalName == "Metalúrgica");
        await _service.SetActiveAsync(inactive.Id, false);

        var active = await _service.ListAsync(new CompanyFilter());
        var inactiveOnly = await _service.ListAsync(new CompanyFilter(InactiveOnly: true));

        active.Should().ContainSingle().Which.LegalName.Should().Be("Padaria Pão Quente Ltda");
        inactiveOnly.Should().ContainSingle().Which.LegalName.Should().Be("Metalúrgica");
    }

    [Fact]
    public async Task List_FiltersByRegime()
    {
        await _service.SaveAsync(NewCompany());
        await _service.SaveAsync(NewCompany(cnpj: OtherValidCnpj, name: "Metalúrgica", regime: TaxRegime.LucroReal));

        var result = await _service.ListAsync(new CompanyFilter(Regime: TaxRegime.LucroReal));

        result.Should().ContainSingle().Which.LegalName.Should().Be("Metalúrgica");
    }

    [Theory]
    [InlineData("padaria")]
    [InlineData("PAO QUENTE")]
    [InlineData("11.222.333")]
    [InlineData("222333000")]
    [InlineData("  padaria  ")]
    [InlineData("pão   quente")]
    [InlineData("quente padaria")]
    [InlineData("PAD")]
    [InlineData("uente lt")]
    [InlineData("11222333000181")]
    [InlineData("11.222.333/0001-81")]
    [InlineData(" 11222333 ")]
    [InlineData("333/0001")]
    [InlineData("0001-81")]
    [InlineData("11 222 333")]
    public async Task List_SearchesNameIgnoringCaseAndAccentsOrCnpj(string search)
    {
        await _service.SaveAsync(NewCompany());
        await _service.SaveAsync(NewCompany(cnpj: OtherValidCnpj, name: "Metalúrgica Souza"));

        var result = await _service.ListAsync(new CompanyFilter(Search: search));

        result.Should().ContainSingle().Which.LegalName.Should().Be("Padaria Pão Quente Ltda");
    }

    [Theory]
    [InlineData("12.ABC.345/01DE-35")]
    [InlineData("12abc345")]
    [InlineData("ABC.345")]
    [InlineData("01de-35")]
    public async Task List_SearchesAlphanumericCnpjWithOrWithoutPunctuation(string search)
    {
        await _service.SaveAsync(NewCompany());
        await _service.SaveAsync(NewCompany(cnpj: OtherValidCnpj, name: "Metalúrgica Souza"));

        var result = await _service.ListAsync(new CompanyFilter(Search: search));

        result.Should().ContainSingle().Which.LegalName.Should().Be("Metalúrgica Souza");
    }

    [Theory]
    [InlineData("   ")]
    [InlineData("")]
    [InlineData(null)]
    public async Task List_BlankSearchReturnsEverything(string? search)
    {
        await _service.SaveAsync(NewCompany());
        await _service.SaveAsync(NewCompany(cnpj: OtherValidCnpj, name: "Metalúrgica Souza"));

        var result = await _service.ListAsync(new CompanyFilter(Search: search));

        result.Should().HaveCount(2);
    }

    [Fact]
    public async Task List_SearchWithUnknownTermReturnsNothing()
    {
        await _service.SaveAsync(NewCompany());

        var result = await _service.ListAsync(new CompanyFilter(Search: "padaria xyz"));

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task List_SortsByLegalNameIgnoringAccents()
    {
        await _service.SaveAsync(NewCompany(name: "Zeta"));
        await _service.SaveAsync(NewCompany(cnpj: OtherValidCnpj, name: "Álamo"));

        var result = await _service.ListAsync(new CompanyFilter());

        result.Select(company => company.LegalName).Should().Equal("Álamo", "Zeta");
    }

    [Fact]
    public async Task Validate_ReportsErrorsWithoutSaving()
    {
        var errors = await _service.ValidateAsync(NewCompany(cnpj: "123", name: ""));

        errors.Select(error => error.Field).Should().BeEquivalentTo([nameof(Company.Cnpj), nameof(Company.LegalName)]);
        _repository.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Validate_AcceptsValidCompanyWithoutSaving()
    {
        var errors = await _service.ValidateAsync(NewCompany());

        errors.Should().BeEmpty();
        _repository.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task SetActive_IgnoresUnknownCompany()
    {
        var action = () => _service.SetActiveAsync(42, false);

        await action.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Save_DuplicatedCnpjOfInactiveCompanySaysItIsInactive()
    {
        await _service.SaveAsync(NewCompany());
        var stored = (await _repository.ListAsync()).Single();
        await _service.SetActiveAsync(stored.Id, false);

        var result = await _service.SaveAsync(NewCompany(name: "Outra"));

        result.Errors.Should().ContainSingle(error => error.Field == nameof(Company.Cnpj)).Which.Message.Should().Contain("inativa");
    }

    [Fact]
    public async Task Save_AllowsKeepingOwnCnpjWhenEditing()
    {
        await _service.SaveAsync(NewCompany());
        var stored = (await _repository.ListAsync()).Single();
        stored.LegalName = "Novo nome";

        var result = await _service.SaveAsync(stored);

        result.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("1234.567")]
    [InlineData("0.001")]
    public async Task Validate_RejectsMoreThanTwoDecimalsInRbt12(string rbt12)
    {
        var company = NewCompany();
        company.Rbt12 = decimal.Parse(rbt12, System.Globalization.CultureInfo.InvariantCulture);

        var errors = await _service.ValidateAsync(company);

        errors.Should().ContainSingle(error => error.Field == nameof(Company.Rbt12)).Which.Message.Should().Contain("duas casas");
    }

    [Fact]
    public async Task Validate_RejectsRbt12AboveStorageLimitAndAcceptsTheLimit()
    {
        var tooBig = NewCompany();
        tooBig.Rbt12 = CompanyService.Rbt12Max + 1;
        var limit = NewCompany();
        limit.Rbt12 = CompanyService.Rbt12Max;

        (await _service.ValidateAsync(tooBig)).Should().ContainSingle(error => error.Field == nameof(Company.Rbt12));
        (await _service.ValidateAsync(limit)).Should().BeEmpty();
    }

    [Fact]
    public async Task Validate_RejectsMoreThanTwoDecimalsInPresumedRate()
    {
        var company = NewCompany(regime: TaxRegime.LucroPresumido);
        company.PresumedProfitRate = 7.555m;

        var errors = await _service.ValidateAsync(company);

        errors.Should().ContainSingle(error => error.Field == nameof(Company.PresumedProfitRate));
    }

    [Fact]
    public async Task List_OrdersNumbersInsideTheNameByValue()
    {
        await _repository.AddAsync(NewCompany(name: "Filial 10"));
        await _repository.AddAsync(NewCompany(name: "Filial 2"));

        var listed = await _service.ListAsync(new CompanyFilter());

        listed.Select(company => company.LegalName).Should().Equal("Filial 2", "Filial 10");
    }
}
