using AwesomeAssertions;
using ContabilDesk.Core.Payroll;
using ContabilDesk.Core.Periods;
using ContabilDesk.Data.Storage;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Data.Tests.Storage;

public sealed class JsonPayrollTablesProviderTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-paytables-{Guid.NewGuid():N}");
    private readonly string _user;
    private readonly string _bundled;

    public JsonPayrollTablesProviderTests()
    {
        _user = Path.Combine(_folder, "user");
        _bundled = Path.Combine(_folder, "bundled");
        Directory.CreateDirectory(_bundled);
        File.Copy(Shipped(), Path.Combine(_bundled, JsonPayrollTablesProvider.FileName));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static string Shipped()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);

        while (!File.Exists(Path.Combine(folder!.FullName, "ContabilDesk.sln")))
        {
            folder = folder.Parent;
        }

        return Path.Combine(folder.FullName, "tables", JsonPayrollTablesProvider.FileName);
    }

    private JsonPayrollTablesProvider Provider => new(_user, _bundled);

    private string Write(string content)
    {
        var path = Path.Combine(_folder, "import.json");
        File.WriteAllText(path, content);
        return path;
    }

    private string Variation(string start, string end, string fgts = "0.08") => File.ReadAllText(Shipped())
        .Replace("\"2026-01\"", $"\"{start}\"")
        .Replace("\"2026-12\"", $"\"{end}\"")
        .Replace("\"fgtsRate\": 0.08", $"\"fgtsRate\": {fgts}");

    [Fact]
    public async Task Load_ReadsTheShippedTablesOfTheRepository()
    {
        var table = (await Provider.LoadAsync()).Should().ContainSingle().Subject;

        table.Should().BeEquivalentTo(PayrollSamples.Table2026, options => options.Excluding(candidate => candidate.Sources));
        table.Sources.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Import_AddsAValidityAndKeepsTheOthers()
    {
        var tables = await Provider.ImportAsync(Write(Variation("2027-01", "2027-12")));

        tables.Select(table => table.ValidityStart).Should().BeEquivalentTo([new YearMonth(2027, 1), new YearMonth(2026, 1)]);
        (await Provider.LoadAsync()).Should().HaveCount(2);
    }

    [Fact]
    public async Task Import_ReplacesTheSameStartAndWinsOverTheShippedFile()
    {
        await Provider.ImportAsync(Write(Variation("2026-01", "2026-12", "0.02")));
        var tables = await Provider.ImportAsync(Write(Variation("2026-01", "2026-12", "0.03")));

        tables.Should().ContainSingle().Which.FgtsRate.Should().Be(0.03m);
    }

    [Theory]
    [InlineData("\"fgtsRate\": 0.08", "\"fgtsRate\": 8")]
    [InlineData("\"fgtsRate\": 0.08,", "")]
    [InlineData("\"dependentDeduction\": 189.59,", "")]
    [InlineData("\"validityEnd\": \"2026-12\"", "\"validityEnd\": \"2025-12\"")]
    [InlineData("{ \"ceiling\": 2902.84, \"rate\": 0.09 }", "{ \"ceiling\": 900, \"rate\": 0.09 }")]
    [InlineData("{ \"rate\": 0.275,", "{ \"ceiling\": 9000, \"rate\": 0.275,")]
    public async Task Import_RefusesInvalidTablesAndKeepsWhatWasThere(string original, string replacement)
    {
        var content = File.ReadAllText(Shipped());
        content.Should().Contain(original);

        var import = () => Provider.ImportAsync(Write(content.Replace(original, replacement)));

        await import.Should().ThrowAsync<PayrollTablesException>();
        File.Exists(Path.Combine(_user, JsonPayrollTablesProvider.FileName)).Should().BeFalse();
    }

    [Fact]
    public async Task Import_RefusesOverlappingValidities()
    {
        await Provider.ImportAsync(Write(Variation("2027-01", "2027-12")));

        var import = () => Provider.ImportAsync(Write(Variation("2027-06", "2028-05")));

        await import.Should().ThrowAsync<PayrollTablesException>().WithMessage("*sobrepõem*");
        (await Provider.LoadAsync()).Should().HaveCount(2);
    }

    [Theory]
    [InlineData("isto não é json")]
    [InlineData("{}")]
    public async Task Import_RefusesUnrelatedFiles(string content)
    {
        var import = () => Provider.ImportAsync(Write(content));

        await import.Should().ThrowAsync<PayrollTablesException>();
    }
}
