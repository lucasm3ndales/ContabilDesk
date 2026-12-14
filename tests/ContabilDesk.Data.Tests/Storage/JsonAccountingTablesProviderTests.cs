using AwesomeAssertions;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Data.Storage;

namespace ContabilDesk.Data.Tests.Storage;

public sealed class JsonAccountingTablesProviderTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabil-tables-{Guid.NewGuid():N}");

    private const string ValidChart = """
        { "bankAccount": "1", "customersAccount": "2", "suppliersAccount": "3",
          "accounts": [ { "code": "1", "name": "Banco" }, { "code": "2", "name": "Clientes" }, { "code": "3", "name": "Fornecedores" }, { "code": "4", "name": "Tarifas" } ] }
        """;

    private const string ValidRules = """
        { "rules": [ { "keyword": "tarifa", "direction": "debit", "account": "4" }, { "keyword": "RENDIMENTO", "account": "4" } ] }
        """;

    public JsonAccountingTablesProviderTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private JsonAccountingTablesProvider Provider(params string[] folders) => new(folders.Length == 0 ? [_folder] : folders);

    private void Write(string name, string content, string? folder = null)
    {
        Directory.CreateDirectory(folder ?? _folder);
        File.WriteAllText(Path.Combine(folder ?? _folder, name), content);
    }

    [Fact]
    public async Task Load_ReadsAccountsRolesAndRules()
    {
        Write(JsonAccountingTablesProvider.ChartFileName, ValidChart);
        Write(JsonAccountingTablesProvider.RulesFileName, ValidRules);

        var tables = await Provider().LoadAsync();

        tables.Accounts.Should().HaveCount(4);
        (tables.BankAccount, tables.CustomersAccount, tables.SuppliersAccount).Should().Be(("1", "2", "3"));
        tables.Rules.Should().Equal(new ClassificationRule("tarifa", RuleDirection.Debit, "4"), new ClassificationRule("RENDIMENTO", RuleDirection.Both, "4"));
    }

    [Fact]
    public async Task Load_FirstFolderThatHasTheFileWins()
    {
        var user = Path.Combine(_folder, "user");
        Write(JsonAccountingTablesProvider.ChartFileName, ValidChart.Replace("Banco", "Banco do usuario"), user);
        Write(JsonAccountingTablesProvider.ChartFileName, ValidChart);
        Write(JsonAccountingTablesProvider.RulesFileName, ValidRules);

        var tables = await Provider(user, _folder).LoadAsync();

        tables.Accounts[0].Name.Should().Be("Banco do usuario");
        tables.Rules.Should().HaveCount(2);
    }

    [Fact]
    public async Task Load_MissingFileSaysWhichOne()
    {
        Write(JsonAccountingTablesProvider.ChartFileName, ValidChart);

        var action = () => Provider().LoadAsync();

        (await action.Should().ThrowAsync<AccountingTablesException>()).Which.Message.Should().Contain(JsonAccountingTablesProvider.RulesFileName);
    }

    [Theory]
    [InlineData("{ quebrado", "arquivo inválido")]
    [InlineData("""{ "bankAccount": "1", "customersAccount": "2", "suppliersAccount": "3", "accounts": [] }""", "ao menos uma conta")]
    [InlineData("""{ "bankAccount": "9", "customersAccount": "2", "suppliersAccount": "3", "accounts": [ { "code": "1", "name": "a" }, { "code": "2", "name": "b" }, { "code": "3", "name": "c" } ] }""", "bankAccount")]
    [InlineData("""{ "bankAccount": "1", "customersAccount": "2", "suppliersAccount": "3", "accounts": [ { "code": "1", "name": "a" }, { "code": "1", "name": "b" }, { "code": "2", "name": "c" }, { "code": "3", "name": "d" } ] }""", "repetidos")]
    [InlineData("""{ "bankAccount": "1", "customersAccount": "2", "suppliersAccount": "3", "accounts": [ { "code": "", "name": "a" } ] }""", "código")]
    public async Task Load_InvalidChartExplainsTheProblem(string chart, string expected)
    {
        Write(JsonAccountingTablesProvider.ChartFileName, chart);
        Write(JsonAccountingTablesProvider.RulesFileName, ValidRules);

        var action = () => Provider().LoadAsync();

        (await action.Should().ThrowAsync<AccountingTablesException>()).Which.Message.Should().Contain(expected);
    }

    [Theory]
    [InlineData("""{ "rules": [ { "keyword": "", "account": "4" } ] }""", "palavra-chave")]
    [InlineData("""{ "rules": [ { "keyword": "X", "account": "99" } ] }""", "\"99\"")]
    [InlineData("""{ "rules": [ { "keyword": "X", "direction": "sideways", "account": "4" } ] }""", "arquivo inválido")]
    public async Task Load_InvalidRuleExplainsTheProblem(string rules, string expected)
    {
        Write(JsonAccountingTablesProvider.ChartFileName, ValidChart);
        Write(JsonAccountingTablesProvider.RulesFileName, rules);

        var action = () => Provider().LoadAsync();

        (await action.Should().ThrowAsync<AccountingTablesException>()).Which.Message.Should().Contain(expected);
    }

    [Fact]
    public async Task Load_EmptyRuleListIsAllowed()
    {
        Write(JsonAccountingTablesProvider.ChartFileName, ValidChart);
        Write(JsonAccountingTablesProvider.RulesFileName, """{ "rules": [] }""");

        (await Provider().LoadAsync()).Rules.Should().BeEmpty();
    }

    [Fact]
    public async Task Read_JoinsSeveralFilesAndAcceptsPartialOnes()
    {
        Write("contas.json", ValidChart);
        Write("regras.json", ValidRules);

        var import = await Provider().ReadAsync([Path.Combine(_folder, "contas.json"), Path.Combine(_folder, "regras.json")]);

        import.Accounts.Should().HaveCount(4);
        import.Rules.Should().HaveCount(2);
        (import.BankAccount, import.CustomersAccount, import.SuppliersAccount).Should().Be(("1", "2", "3"));
    }

    [Theory]
    [InlineData("{ quebrado", "arquivo inválido")]
    [InlineData("""{ "outra": 1 }""", "não encontrei contas nem regras")]
    public async Task Read_InvalidFileExplainsTheProblem(string content, string expected)
    {
        Write("errado.json", content);

        var action = () => Provider().ReadAsync([Path.Combine(_folder, "errado.json")]);

        (await action.Should().ThrowAsync<AccountingTablesException>()).Which.Message.Should().Contain("errado.json").And.Contain(expected);
    }

    [Fact]
    public async Task Read_MissingFileIsReportedAsAParameterProblem()
    {
        var action = () => Provider().ReadAsync([Path.Combine(_folder, "sumiu.json")]);

        await action.Should().ThrowAsync<AccountingTablesException>();
    }

    [Fact]
    public async Task ShippedDefaultTables_AreValid()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ContabilDesk.sln")))
        {
            directory = directory.Parent;
        }

        directory.Should().NotBeNull();

        var tables = await Provider(Path.Combine(directory!.FullName, "tables")).LoadAsync();

        tables.Rules.Should().NotBeEmpty();
        tables.Accounts.Select(account => account.Code).Should().Contain([tables.BankAccount, tables.CustomersAccount, tables.SuppliersAccount]);
    }
}
