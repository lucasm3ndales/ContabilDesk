using AwesomeAssertions;
using ContabilDesk.Core.Registry;
using ContabilDesk.Sefaz.Registry;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Sefaz.Tests.Registry;

public class FallbackCnpjLookupTests
{
    private static CnpjRegistration Registration(string source) =>
        new("EMPRESA", true, "ATIVA", false, false, [], source);

    private static FakeCnpjLookup Fake(CnpjLookupResult result) => new() { Result = result };

    [Fact]
    public async Task Lookup_UsesFirstProviderWhenItAnswers()
    {
        var first = Fake(CnpjLookupResult.Found(Registration("A")));
        var second = Fake(CnpjLookupResult.Found(Registration("B")));

        var result = await new FallbackCnpjLookup([first, second]).LookupAsync("11222333000181");

        result.Registration!.Source.Should().Be("A");
        second.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Lookup_FallsBackWhenFirstIsUnavailable()
    {
        var first = Fake(CnpjLookupResult.Unavailable());
        var second = Fake(CnpjLookupResult.Found(Registration("B")));

        var result = await new FallbackCnpjLookup([first, second]).LookupAsync("11222333000181");

        result.Registration!.Source.Should().Be("B");
    }

    [Fact]
    public async Task Lookup_DoesNotAskAnotherProviderAfterNotFound()
    {
        var first = Fake(CnpjLookupResult.NotFound());
        var second = Fake(CnpjLookupResult.Found(Registration("B")));

        var result = await new FallbackCnpjLookup([first, second]).LookupAsync("11222333000181");

        result.Status.Should().Be(CnpjLookupStatus.NotFound);
        second.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Lookup_IsUnavailableWhenAllProvidersAre()
    {
        var result = await new FallbackCnpjLookup([Fake(CnpjLookupResult.Unavailable()), Fake(CnpjLookupResult.Unavailable())])
            .LookupAsync("11222333000181");

        result.Status.Should().Be(CnpjLookupStatus.Unavailable);
    }
}
