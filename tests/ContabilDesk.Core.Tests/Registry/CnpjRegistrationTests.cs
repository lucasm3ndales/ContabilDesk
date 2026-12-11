using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Registry;

namespace ContabilDesk.Core.Tests.Registry;

public class CnpjRegistrationTests
{
    private static CnpjRegistration Create(bool simples = false, bool mei = false, params (int Year, string Form)[] history) =>
        new("EMPRESA", true, "ATIVA", simples, mei, history.Select(entry => new TaxRegimeEntry(entry.Year, entry.Form)).ToList(), "Teste");

    [Fact]
    public void SuggestRegime_SimplesOptionWinsOverHistory()
    {
        var suggestion = Create(simples: true, history: (2024, "LUCRO REAL")).SuggestRegime();

        suggestion!.Regime.Should().Be(TaxRegime.SimplesNacional);
        suggestion.Basis.Should().Contain("Simples");
    }

    [Fact]
    public void SuggestRegime_MeiIsSimplesNacional()
    {
        var suggestion = Create(mei: true).SuggestRegime();

        suggestion!.Regime.Should().Be(TaxRegime.SimplesNacional);
        suggestion.Basis.Should().Contain("MEI");
    }

    [Theory]
    [InlineData("LUCRO REAL", TaxRegime.LucroReal)]
    [InlineData("lucro real", TaxRegime.LucroReal)]
    [InlineData("LUCRO PRESUMIDO", TaxRegime.LucroPresumido)]
    [InlineData("  Lucro Presumido ", TaxRegime.LucroPresumido)]
    public void SuggestRegime_ReadsLucroFromLatestEcf(string form, TaxRegime expected)
    {
        var suggestion = Create(history: (2024, form)).SuggestRegime();

        suggestion!.Regime.Should().Be(expected);
        suggestion.Basis.Should().Be("ECF 2024");
    }

    [Fact]
    public void SuggestRegime_UsesMostRecentYearRegardlessOfOrder()
    {
        var suggestion = Create(history: [(2024, "LUCRO PRESUMIDO"), (2021, "LUCRO REAL"), (2022, "LUCRO REAL")]).SuggestRegime();

        suggestion!.Regime.Should().Be(TaxRegime.LucroPresumido);
        suggestion.Basis.Should().Be("ECF 2024");
    }

    [Theory]
    [InlineData("LUCRO ARBITRADO")]
    [InlineData("IMUNE DO IRPJ")]
    [InlineData("ISENTA DO IRPJ")]
    [InlineData("")]
    [InlineData("QUALQUER COISA")]
    public void SuggestRegime_ReturnsNothingForOtherForms(string form)
    {
        Create(history: (2024, form)).SuggestRegime().Should().BeNull();
    }

    [Fact]
    public void SuggestRegime_ReturnsNothingWithoutHistory()
    {
        Create().SuggestRegime().Should().BeNull();
    }
}
