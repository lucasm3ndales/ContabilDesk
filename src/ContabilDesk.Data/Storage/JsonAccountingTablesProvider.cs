using System.Text.Json;
using System.Text.Json.Serialization;
using ContabilDesk.Core.Accounting;

namespace ContabilDesk.Data.Storage;

public sealed class JsonAccountingTablesProvider(IReadOnlyList<string> folders) : IAccountingTablesProvider
{
    public const string ChartFileName = "chart-of-accounts.json";
    public const string RulesFileName = "classification-rules.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public async Task<AccountingTables> LoadAsync()
    {
        var chart = await ReadAsync<ChartFile>(ChartFileName);
        var rules = await ReadAsync<RulesFile>(RulesFileName);
        var accounts = (chart.Accounts ?? []).Select(account => new Account((account.Code ?? string.Empty).Trim(), (account.Name ?? string.Empty).Trim())).ToList();

        if (accounts.Count == 0 || accounts.Any(account => account.Code.Length == 0))
        {
            throw new AccountingTablesException($"{ChartFileName}: informe ao menos uma conta e o código de todas.");
        }

        if (accounts.Select(account => account.Code).Distinct().Count() != accounts.Count)
        {
            throw new AccountingTablesException($"{ChartFileName}: há códigos de conta repetidos.");
        }

        var bank = RequireAccount(accounts, chart.BankAccount, "bankAccount");
        var customers = RequireAccount(accounts, chart.CustomersAccount, "customersAccount");
        var suppliers = RequireAccount(accounts, chart.SuppliersAccount, "suppliersAccount");
        var parsedRules = new List<ClassificationRule>();

        foreach (var rule in rules.Rules ?? [])
        {
            var keyword = (rule.Keyword ?? string.Empty).Trim();

            if (keyword.Length == 0)
            {
                throw new AccountingTablesException($"{RulesFileName}: toda regra precisa de uma palavra-chave.");
            }

            var account = (rule.Account ?? string.Empty).Trim();

            if (accounts.All(candidate => candidate.Code != account))
            {
                throw new AccountingTablesException($"{RulesFileName}: a regra \"{keyword}\" usa a conta \"{account}\", que não existe em {ChartFileName}.");
            }

            parsedRules.Add(new ClassificationRule(keyword, rule.Direction ?? RuleDirection.Both, account));
        }

        return new AccountingTables(accounts, bank, customers, suppliers, parsedRules);
    }

    private static string RequireAccount(List<Account> accounts, string? code, string field)
    {
        var trimmed = (code ?? string.Empty).Trim();

        if (accounts.All(account => account.Code != trimmed))
        {
            throw new AccountingTablesException($"{ChartFileName}: o campo {field} (\"{trimmed}\") não corresponde a nenhuma conta.");
        }

        return trimmed;
    }

    private async Task<T> ReadAsync<T>(string fileName) where T : class, new()
    {
        var path = folders.Select(folder => Path.Combine(folder, fileName)).FirstOrDefault(File.Exists)
            ?? throw new AccountingTablesException($"Arquivo de parâmetros não encontrado: {fileName}.");

        try
        {
            await using var stream = File.OpenRead(path);

            return await JsonSerializer.DeserializeAsync<T>(stream, Options) ?? new T();
        }
        catch (JsonException exception)
        {
            throw new AccountingTablesException($"{fileName}: arquivo inválido ({exception.Message}).");
        }
    }

    private sealed class ChartFile
    {
        public string? BankAccount { get; set; }

        public string? CustomersAccount { get; set; }

        public string? SuppliersAccount { get; set; }

        public List<AccountFile>? Accounts { get; set; }
    }

    private sealed class AccountFile
    {
        public string? Code { get; set; }

        public string? Name { get; set; }
    }

    private sealed class RulesFile
    {
        public List<RuleFile>? Rules { get; set; }
    }

    private sealed class RuleFile
    {
        public string? Keyword { get; set; }

        public RuleDirection? Direction { get; set; }

        public string? Account { get; set; }
    }
}
