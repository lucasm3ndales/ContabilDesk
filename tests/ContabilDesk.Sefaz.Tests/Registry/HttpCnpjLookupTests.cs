using System.Net;
using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Registry;
using ContabilDesk.Sefaz.Registry;

namespace ContabilDesk.Sefaz.Tests.Registry;

public class HttpCnpjLookupTests
{
    private const string Address = "https://example.test/cnpj/{0}";

    private const string LucroRealJson = """
        {
          "cnpj": "90000103000144",
          "razao_social": "EMPRESA LUCRO REAL SA (TESTE)",
          "situacao_cadastral": 2,
          "descricao_situacao_cadastral": "ATIVA",
          "opcao_pelo_simples": false,
          "opcao_pelo_mei": false,
          "regime_tributario": [
            { "ano": 2023, "cnpj_da_scp": null, "forma_de_tributacao": "LUCRO REAL", "quantidade_de_escrituracoes": 1 },
            { "ano": 2024, "cnpj_da_scp": null, "forma_de_tributacao": "LUCRO REAL", "quantidade_de_escrituracoes": 1 }
          ],
          "qsa": []
        }
        """;

    private static HttpCnpjLookup Create(StubHandler handler) => new(new HttpClient(handler), Address, "Teste");

    [Fact]
    public async Task Lookup_ReturnsRegistrationAndSuggestionFromJson()
    {
        var result = await Create(StubHandler.Returning(HttpStatusCode.OK, LucroRealJson)).LookupAsync("90000103000144");

        result.Status.Should().Be(CnpjLookupStatus.Found);
        var registration = result.Registration!;
        registration.LegalName.Should().Be("EMPRESA LUCRO REAL SA (TESTE)");
        registration.IsActive.Should().BeTrue();
        registration.Situation.Should().Be("ATIVA");
        registration.Source.Should().Be("Teste");
        registration.SuggestRegime()!.Regime.Should().Be(TaxRegime.LucroReal);
        registration.SuggestRegime()!.Basis.Should().Be("ECF 2024");
    }

    [Fact]
    public async Task Lookup_SendsNormalizedCnpjInTheAddress()
    {
        var handler = StubHandler.Returning(HttpStatusCode.OK, LucroRealJson);

        await Create(handler).LookupAsync("12ABC34501DE35");

        handler.Requests.Should().ContainSingle().Which.ToString().Should().Be("https://example.test/cnpj/12ABC34501DE35");
    }

    [Fact]
    public async Task Lookup_ReadsSimplesAndInactiveSituation()
    {
        const string json = """
            { "razao_social": "PADARIA LTDA", "situacao_cadastral": 8, "descricao_situacao_cadastral": "BAIXADA",
              "opcao_pelo_simples": true, "opcao_pelo_mei": false, "regime_tributario": [] }
            """;

        var registration = (await Create(StubHandler.Returning(HttpStatusCode.OK, json)).LookupAsync("11222333000181")).Registration!;

        registration.IsActive.Should().BeFalse();
        registration.Situation.Should().Be("BAIXADA");
        registration.IsSimples.Should().BeTrue();
        registration.SuggestRegime()!.Regime.Should().Be(TaxRegime.SimplesNacional);
    }

    [Fact]
    public async Task Lookup_ToleratesMissingOptionalFieldsAndStringCodes()
    {
        const string json = """{ "razao_social": "EMPRESA NOVA LTDA", "situacao_cadastral": "2" }""";

        var registration = (await Create(StubHandler.Returning(HttpStatusCode.OK, json)).LookupAsync("11222333000181")).Registration!;

        registration.IsActive.Should().BeTrue();
        registration.Situation.Should().Be("ATIVA");
        registration.TaxRegimeHistory.Should().BeEmpty();
        registration.SuggestRegime().Should().BeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task Lookup_TreatsNotFoundAndBadRequestAsNotFound(HttpStatusCode status)
    {
        var result = await Create(StubHandler.Returning(status, """{"message":"não encontrado"}""")).LookupAsync("11222333000181");

        result.Status.Should().Be(CnpjLookupStatus.NotFound);
        result.Registration.Should().BeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Lookup_TreatsOtherErrorsAsUnavailable(HttpStatusCode status)
    {
        var result = await Create(StubHandler.Returning(status)).LookupAsync("11222333000181");

        result.Status.Should().Be(CnpjLookupStatus.Unavailable);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"razao_social": "  "}""")]
    [InlineData("""{"razao_social": 5}""")]
    public async Task Lookup_TreatsUnusableBodyAsUnavailable(string body)
    {
        var result = await Create(StubHandler.Returning(HttpStatusCode.OK, body)).LookupAsync("11222333000181");

        result.Status.Should().Be(CnpjLookupStatus.Unavailable);
    }

    [Fact]
    public async Task Lookup_TreatsNetworkFailureAndTimeoutAsUnavailable()
    {
        (await Create(StubHandler.Throwing(new HttpRequestException("sem internet"))).LookupAsync("11222333000181"))
            .Status.Should().Be(CnpjLookupStatus.Unavailable);
        (await Create(StubHandler.Throwing(new TaskCanceledException("timeout"))).LookupAsync("11222333000181"))
            .Status.Should().Be(CnpjLookupStatus.Unavailable);
    }

    [Fact]
    public async Task Lookup_PropagatesCancellationRequestedByTheCaller()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        var lookup = Create(new StubHandler(_ => throw new TaskCanceledException()));

        var action = () => lookup.LookupAsync("11222333000181", source.Token);

        await action.Should().ThrowAsync<OperationCanceledException>();
    }
}
