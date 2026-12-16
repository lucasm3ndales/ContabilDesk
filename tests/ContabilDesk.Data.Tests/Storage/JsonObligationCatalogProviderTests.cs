using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Obligations;
using ContabilDesk.Data.Storage;

namespace ContabilDesk.Data.Tests.Storage;

public sealed class JsonObligationCatalogProviderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"contabildesk-obligations-{Guid.NewGuid():N}");
    private readonly string _user;
    private readonly string _bundled;

    public JsonObligationCatalogProviderTests()
    {
        _user = Path.Combine(_root, "usuario");
        _bundled = Path.Combine(_root, "app");
        Directory.CreateDirectory(_bundled);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private JsonObligationCatalogProvider Create() => new(_user, _bundled);

    private string Write(string folder, string content, string name = JsonObligationCatalogProvider.FileName)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name);
        File.WriteAllText(path, content);
        return path;
    }

    private static string Catalog(string name, string extra = "") =>
        $$"""{ "obligations": [ { "code": "a", "name": "{{name}}", "area": "Fiscal", "regimes": ["SimplesNacional"] {{extra}} } ] }""";

    private static string ShippedFile()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (!File.Exists(Path.Combine(directory!.FullName, "ContabilDesk.sln")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory.FullName, "tables", JsonObligationCatalogProvider.FileName);
    }

    [Fact]
    public async Task ShippedList_IsValidMarkedAsExampleAndCoversEveryRegime()
    {
        File.Copy(ShippedFile(), Path.Combine(_bundled, JsonObligationCatalogProvider.FileName));

        var catalog = await Create().LoadAsync();

        catalog.IsExample.Should().BeTrue();

        foreach (var regime in Enum.GetValues<TaxRegime>())
        {
            catalog.Definitions.Should().Contain(definition => definition.Applies(regime, 1));
        }
    }

    [Fact]
    public async Task Import_ReplacesTheBundledListInTheDataFolder()
    {
        Write(_bundled, Catalog("Do aplicativo"));
        var chosen = Write(_root, Catalog("Do escritório", """, "annualMonth": 3"""), "minha.json");

        var catalog = await Create().ImportAsync(chosen);

        var definition = catalog.Definitions.Should().ContainSingle().Subject;
        (definition.Name, definition.AnnualMonth, catalog.IsExample).Should().Be(("Do escritório", 3, false));
        (await Create().LoadAsync()).Definitions.Single().Name.Should().Be("Do escritório");
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{ "obligations": [] }""")]
    [InlineData("""{ "obligations": [ { "code": "a", "name": "A", "area": "Outra", "regimes": ["SimplesNacional"] } ] }""")]
    [InlineData("""{ "obligations": [ { "code": "a", "name": "A", "area": "1", "regimes": ["SimplesNacional"] } ] }""")]
    [InlineData("""{ "obligations": [ { "code": "a", "name": "A", "area": "Fiscal", "regimes": [] } ] }""")]
    [InlineData("""{ "obligations": [ { "code": "a", "name": "A", "area": "Fiscal", "regimes": ["SimplesNacional"], "annualMonth": 13 } ] }""")]
    [InlineData("""{ "obligations": [ { "code": "", "name": "A", "area": "Fiscal", "regimes": ["SimplesNacional"] } ] }""")]
    [InlineData("""{ "obligations": [ { "code": "a", "name": "A", "area": "Fiscal", "regimes": ["SimplesNacional"] }, { "code": "A", "name": "B", "area": "Fiscal", "regimes": ["SimplesNacional"] } ] }""")]
    public async Task Import_RefusesABadFileAndKeepsTheCurrentList(string content)
    {
        Write(_bundled, Catalog("Atual"));
        var chosen = Write(_root, content, "ruim.json");

        var import = () => Create().ImportAsync(chosen);

        await import.Should().ThrowAsync<ObligationCatalogException>();
        (await Create().LoadAsync()).Definitions.Single().Name.Should().Be("Atual");
    }
}
