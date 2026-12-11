using AwesomeAssertions;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Settings;
using ContabilDesk.Core.Selection;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Selection;

public class WorkSelectionTests
{
    private readonly FakeCompanyRepository _repository = new();
    private readonly FakeSettingStore _settings = new();
    private readonly CompanyService _companyService;

    public WorkSelectionTests()
    {
        _companyService = new CompanyService(_repository);
    }

    private WorkSelection CreateSelection(DateTimeOffset? now = null) =>
        new(_companyService, _settings, new FixedTimeProvider(now ?? new DateTimeOffset(2026, 12, 11, 10, 0, 0, TimeSpan.FromHours(-3))));

    private async Task<Company> AddCompanyAsync(string cnpj = "11222333000181", string name = "Padaria")
    {
        await _companyService.SaveAsync(new Company { Cnpj = cnpj, LegalName = name, TaxRegime = TaxRegime.LucroReal });
        return (await _repository.ListAsync()).First(company => company.Cnpj == cnpj);
    }

    [Fact]
    public async Task Initialize_DefaultsToPreviousMonthOfSystemClock()
    {
        var selection = CreateSelection();

        await selection.InitializeAsync();

        selection.Period.Should().Be(new YearMonth(2026, 11));
        selection.Company.Should().BeNull();
    }

    [Fact]
    public async Task Initialize_UsesLocalClockNotUtc()
    {
        var selection = CreateSelection(new DateTimeOffset(2026, 1, 1, 1, 0, 0, TimeSpan.FromHours(-3)));

        await selection.InitializeAsync();

        selection.Period.Should().Be(new YearMonth(2025, 12));
    }

    [Fact]
    public async Task Initialize_RestoresStoredSelection()
    {
        var company = await AddCompanyAsync();
        await _settings.SetAsync(SettingKeys.SelectedCompany, company.Id.ToString());
        await _settings.SetAsync(SettingKeys.SelectedPeriod, "2026-03");
        var selection = CreateSelection();

        await selection.InitializeAsync();

        selection.Company!.Id.Should().Be(company.Id);
        selection.Period.Should().Be(new YearMonth(2026, 3));
    }

    [Fact]
    public async Task Initialize_IgnoresInactiveOrMissingStoredCompany()
    {
        var company = await AddCompanyAsync();
        await _companyService.SetActiveAsync(company.Id, false);
        await _settings.SetAsync(SettingKeys.SelectedCompany, company.Id.ToString());
        var selection = CreateSelection();

        await selection.InitializeAsync();

        selection.Company.Should().BeNull();
    }

    [Fact]
    public async Task Initialize_IgnoresCorruptedStoredValues()
    {
        await _settings.SetAsync(SettingKeys.SelectedCompany, "abc");
        await _settings.SetAsync(SettingKeys.SelectedPeriod, "xyz");
        var selection = CreateSelection();

        await selection.InitializeAsync();

        selection.Company.Should().BeNull();
        selection.Period.Should().Be(new YearMonth(2026, 11));
    }

    [Fact]
    public async Task SelectCompany_PersistsAndRaisesChanged()
    {
        var company = await AddCompanyAsync();
        var selection = CreateSelection();
        await selection.InitializeAsync();
        var raised = 0;
        selection.Changed += () => raised++;

        await selection.SelectCompanyAsync(company);
        await selection.SelectCompanyAsync(company);

        selection.Company.Should().BeSameAs(company);
        _settings.Values[SettingKeys.SelectedCompany].Should().Be(company.Id.ToString());
        raised.Should().Be(1);
    }

    [Fact]
    public async Task SelectCompany_NullRemovesStoredValue()
    {
        var company = await AddCompanyAsync();
        var selection = CreateSelection();
        await selection.InitializeAsync();
        await selection.SelectCompanyAsync(company);

        await selection.SelectCompanyAsync(null);

        selection.Company.Should().BeNull();
        _settings.Values.Should().NotContainKey(SettingKeys.SelectedCompany);
    }

    [Fact]
    public async Task SelectPeriod_PersistsAndRaisesChanged()
    {
        var selection = CreateSelection();
        await selection.InitializeAsync();
        var raised = 0;
        selection.Changed += () => raised++;

        await selection.SelectPeriodAsync(new YearMonth(2026, 8));
        await selection.SelectPeriodAsync(new YearMonth(2026, 8));

        selection.Period.Should().Be(new YearMonth(2026, 8));
        _settings.Values[SettingKeys.SelectedPeriod].Should().Be("2026-08");
        raised.Should().Be(1);
    }

    [Fact]
    public async Task Revalidate_ClearsCompanyThatBecameInactive()
    {
        var company = await AddCompanyAsync();
        var selection = CreateSelection();
        await selection.InitializeAsync();
        await selection.SelectCompanyAsync(company);
        await _companyService.SetActiveAsync(company.Id, false);

        await selection.RevalidateAsync();

        selection.Company.Should().BeNull();
    }

    [Fact]
    public async Task Revalidate_RefreshesEditedCompany()
    {
        var company = await AddCompanyAsync();
        var selection = CreateSelection();
        await selection.InitializeAsync();
        await selection.SelectCompanyAsync(company);
        var edited = (await _repository.FindAsync(company.Id))!;
        edited.LegalName = "Novo Nome";
        await _companyService.SaveAsync(edited);

        await selection.RevalidateAsync();

        selection.Company!.LegalName.Should().Be("Novo Nome");
    }
}
