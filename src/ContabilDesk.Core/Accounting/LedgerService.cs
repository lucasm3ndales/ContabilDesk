using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Search;

namespace ContabilDesk.Core.Accounting;

public sealed class LedgerService(ILedgerRepository repository, IAccountingFiles files) : IAccountingTablesProvider
{
    public const int CodeMaxLength = 30;
    public const int NameMaxLength = 100;
    public const int KeywordMaxLength = 60;

    public const string MissingPostingMessage = "Escolha as contas do banco, de clientes e de fornecedores em Configurações, na aba Contas dos lançamentos.";
    public const string EmptyImportMessage = "Os arquivos escolhidos não têm contas nem regras.";

    private readonly SemaphoreSlim _seedGate = new(1, 1);

    public async Task<AccountingTables> LoadAsync()
    {
        await SeedAsync();

        var accounts = await repository.ListAccountsAsync();
        var posting = await repository.GetPostingAccountsAsync();
        var active = accounts.Where(account => account.IsActive).Select(account => account.Code).ToHashSet();

        if (!active.Contains(posting.Bank) || !active.Contains(posting.Customers) || !active.Contains(posting.Suppliers))
        {
            throw new AccountingTablesException(MissingPostingMessage);
        }

        var rules = (await repository.ListRulesAsync())
            .Where(rule => rule.IsActive)
            .OrderBy(rule => rule.Id)
            .Select(rule => new ClassificationRule(rule.Keyword, rule.Direction, rule.AccountCode))
            .ToList();

        return new AccountingTables(
            accounts.Select(account => new Account(account.Code, account.Name, account.IsActive)).ToList(),
            posting.Bank,
            posting.Customers,
            posting.Suppliers,
            rules);
    }

    public async Task SeedAsync()
    {
        await _seedGate.WaitAsync();

        try
        {
            if ((await repository.ListAccountsAsync()).Count > 0)
            {
                return;
            }

            var tables = await files.LoadAsync();
            var accounts = tables.Accounts.Select(account => new LedgerAccount { Code = account.Code, Name = account.Name }).ToList();
            var rules = tables.Rules
                .DistinctBy(rule => (TextNormalizer.Words(rule.Keyword), rule.Direction))
                .Select(rule => new KeywordRule { Keyword = rule.Keyword.Trim(), Direction = rule.Direction, AccountCode = rule.AccountCode })
                .ToList();

            await repository.ApplyAsync(new LedgerChanges(accounts, rules, new PostingAccounts(tables.BankAccount, tables.CustomersAccount, tables.SuppliersAccount)));
        }
        finally
        {
            _seedGate.Release();
        }
    }

    public async Task<IReadOnlyList<LedgerAccount>> ListAccountsAsync(LedgerFilter filter)
    {
        var terms = Terms(filter.Search);

        return (await repository.ListAccountsAsync())
            .Where(account => account.IsActive != filter.InactiveOnly)
            .Where(account => Matches(terms, $"{account.Code} {account.Name}"))
            .OrderBy(account => account.Code, TextSearch.CreateOrder())
            .ToList();
    }

    public async Task<IReadOnlyList<KeywordRule>> ListRulesAsync(LedgerFilter filter)
    {
        var terms = Terms(filter.Search);
        var names = (await repository.ListAccountsAsync()).ToDictionary(account => account.Code, account => account.Name);

        return (await repository.ListRulesAsync())
            .Where(rule => rule.IsActive != filter.InactiveOnly)
            .Where(rule => Matches(terms, $"{rule.Keyword} {rule.AccountCode} {names.GetValueOrDefault(rule.AccountCode)}"))
            .OrderBy(rule => rule.Keyword, TextSearch.CreateOrder())
            .ThenBy(rule => rule.Id)
            .ToList();
    }

    public Task<PostingAccounts> GetPostingAccountsAsync() => repository.GetPostingAccountsAsync();

    public async Task<bool> IsAccountUsedAsync(string code)
    {
        var posting = await repository.GetPostingAccountsAsync();

        return code == posting.Bank
            || code == posting.Customers
            || code == posting.Suppliers
            || (await repository.ListRulesAsync()).Any(rule => rule.AccountCode == code)
            || await repository.HasEntriesAsync(code);
    }

    public async Task<SaveResult> SaveAccountAsync(LedgerAccount account)
    {
        var all = await repository.ListAccountsAsync();
        var stored = account.Id == 0 ? null : all.FirstOrDefault(candidate => candidate.Id == account.Id);
        var candidate = new LedgerAccount
        {
            Id = account.Id,
            Code = account.Code.Trim(),
            Name = account.Name.Trim(),
            IsActive = stored?.IsActive ?? true
        };
        var errors = new List<ValidationError>();

        if (stored is not null && candidate.Code != stored.Code && await IsAccountUsedAsync(stored.Code))
        {
            errors.Add(new ValidationError(nameof(LedgerAccount.Code), "Esta conta já está em uso e o código não pode mudar."));
        }
        else if (CodeProblem(candidate.Code) is { } codeProblem)
        {
            errors.Add(new ValidationError(nameof(LedgerAccount.Code), codeProblem));
        }
        else if (all.FirstOrDefault(other => other.Id != candidate.Id && SameCode(other.Code, candidate.Code)) is { } duplicate)
        {
            errors.Add(new ValidationError(nameof(LedgerAccount.Code), duplicate.IsActive
                ? "Já existe uma conta com este código."
                : "Já existe uma conta inativa com este código. Reative-a na lista."));
        }

        if (NameProblem(candidate.Name) is { } nameProblem)
        {
            errors.Add(new ValidationError(nameof(LedgerAccount.Name), nameProblem));
        }

        if (errors.Count > 0)
        {
            return SaveResult.Failure(errors);
        }

        await repository.ApplyAsync(new LedgerChanges([candidate], []));
        return SaveResult.Success();
    }

    public async Task<SaveResult> SetAccountActiveAsync(int id, bool isActive)
    {
        var account = (await repository.ListAccountsAsync()).FirstOrDefault(candidate => candidate.Id == id);

        if (account is null)
        {
            return SaveResult.Success();
        }

        if (!isActive)
        {
            var posting = await repository.GetPostingAccountsAsync();

            if (account.Code == posting.Bank || account.Code == posting.Customers || account.Code == posting.Suppliers)
            {
                return Refuse($"A conta {account.Code} é usada nos lançamentos. Escolha outra na aba Contas dos lançamentos antes de inativar.");
            }

            var companies = await repository.CountCompaniesAsync(account.Code);

            if (companies > 0)
            {
                return Refuse($"A conta {account.Code} é a conta do banco de {companies} empresa(s). Altere o cadastro dessas empresas antes de inativar.");
            }

            var rules = (await repository.ListRulesAsync()).Count(rule => rule.IsActive && rule.AccountCode == account.Code);

            if (rules > 0)
            {
                return Refuse($"A conta {account.Code} é usada por {rules} regra(s) ativa(s). Altere ou inative essas regras antes.");
            }
        }

        account.IsActive = isActive;
        await repository.ApplyAsync(new LedgerChanges([account], []));
        return SaveResult.Success();
    }

    public async Task<SaveResult> SaveRuleAsync(KeywordRule rule)
    {
        var all = await repository.ListRulesAsync();
        var stored = rule.Id == 0 ? null : all.FirstOrDefault(candidate => candidate.Id == rule.Id);
        var candidate = new KeywordRule
        {
            Id = rule.Id,
            Keyword = rule.Keyword.Trim(),
            Direction = rule.Direction,
            AccountCode = rule.AccountCode.Trim(),
            IsActive = stored?.IsActive ?? true
        };
        var errors = new List<ValidationError>();

        if (KeywordProblem(candidate.Keyword) is { } keywordProblem)
        {
            errors.Add(new ValidationError(nameof(KeywordRule.Keyword), keywordProblem));
        }
        else if (FindConflict(all, candidate) is { } conflict)
        {
            errors.Add(new ValidationError(nameof(KeywordRule.Keyword), conflict.IsActive
                ? "Já existe uma regra com essa palavra-chave para esse tipo de movimento."
                : "Já existe uma regra inativa com essa palavra-chave. Reative-a na lista."));
        }

        var accounts = await repository.ListAccountsAsync();

        if (!accounts.Any(account => account.IsActive && account.Code == candidate.AccountCode))
        {
            errors.Add(new ValidationError(nameof(KeywordRule.AccountCode), "Escolha a conta."));
        }

        if (errors.Count > 0)
        {
            return SaveResult.Failure(errors);
        }

        await repository.ApplyAsync(new LedgerChanges([], [candidate]));
        return SaveResult.Success();
    }

    public async Task<SaveResult> SetRuleActiveAsync(int id, bool isActive)
    {
        var all = await repository.ListRulesAsync();
        var rule = all.FirstOrDefault(candidate => candidate.Id == id);

        if (rule is null)
        {
            return SaveResult.Success();
        }

        if (isActive)
        {
            var accounts = await repository.ListAccountsAsync();

            if (!accounts.Any(account => account.IsActive && account.Code == rule.AccountCode))
            {
                return Refuse($"A conta {rule.AccountCode} desta regra está inativa. Reative a conta primeiro.");
            }

            if (FindConflict(all.Where(other => other.IsActive), rule) is not null)
            {
                return Refuse($"Já existe outra regra ativa com a palavra-chave \"{rule.Keyword}\" para esse tipo de movimento.");
            }
        }

        rule.IsActive = isActive;
        await repository.ApplyAsync(new LedgerChanges([], [rule]));
        return SaveResult.Success();
    }

    public async Task<SaveResult> SavePostingAccountsAsync(PostingAccounts posting)
    {
        var active = (await repository.ListAccountsAsync()).Where(account => account.IsActive).Select(account => account.Code).ToHashSet();
        var errors = new List<ValidationError>();

        if (!active.Contains(posting.Bank))
        {
            errors.Add(new ValidationError(nameof(PostingAccounts.Bank), "Escolha a conta do banco."));
        }

        if (!active.Contains(posting.Customers))
        {
            errors.Add(new ValidationError(nameof(PostingAccounts.Customers), "Escolha a conta de clientes."));
        }

        if (!active.Contains(posting.Suppliers))
        {
            errors.Add(new ValidationError(nameof(PostingAccounts.Suppliers), "Escolha a conta de fornecedores."));
        }

        if (errors.Count > 0)
        {
            return SaveResult.Failure(errors);
        }

        await repository.ApplyAsync(new LedgerChanges([], [], posting));
        return SaveResult.Success();
    }

    public async Task<ImportSummary> ImportAsync(IReadOnlyList<string> paths)
    {
        await SeedAsync();

        var import = await files.ReadAsync(paths);
        var hasPosting = import.BankAccount is not null || import.CustomersAccount is not null || import.SuppliersAccount is not null;

        if (import.Accounts.Count == 0 && import.Rules.Count == 0 && !hasPosting)
        {
            throw new AccountingTablesException(EmptyImportMessage);
        }

        var accounts = (await repository.ListAccountsAsync()).ToList();
        var changedAccounts = MergeAccounts(accounts, import.Accounts);
        var changedRules = MergeRules((await repository.ListRulesAsync()).ToList(), accounts, import.Rules);
        var posting = hasPosting ? await MergePostingAsync(accounts, import) : null;

        await repository.ApplyAsync(new LedgerChanges(changedAccounts, changedRules, posting));

        return new ImportSummary(
            changedAccounts.Count(account => account.Id == 0),
            changedAccounts.Count(account => account.Id != 0),
            changedRules.Count(rule => rule.Id == 0),
            changedRules.Count(rule => rule.Id != 0));
    }

    private static List<LedgerAccount> MergeAccounts(List<LedgerAccount> accounts, IReadOnlyList<Account> imported)
    {
        var changed = new List<LedgerAccount>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in imported)
        {
            var code = item.Code.Trim();
            var name = item.Name.Trim();

            if ((CodeProblem(code) ?? NameProblem(name)) is { } problem)
            {
                throw new AccountingTablesException($"Conta \"{code}\": {problem}");
            }

            if (!seen.Add(code))
            {
                throw new AccountingTablesException($"O código de conta \"{code}\" aparece mais de uma vez.");
            }

            var existing = accounts.FirstOrDefault(account => SameCode(account.Code, code));

            if (existing is null)
            {
                existing = new LedgerAccount { Code = code, Name = name };
                accounts.Add(existing);
                changed.Add(existing);
            }
            else if (existing.Name != name || !existing.IsActive)
            {
                existing.Name = name;
                existing.IsActive = true;
                changed.Add(existing);
            }
        }

        return changed;
    }

    private static List<KeywordRule> MergeRules(List<KeywordRule> rules, List<LedgerAccount> accounts, IReadOnlyList<ClassificationRule> imported)
    {
        var changed = new List<KeywordRule>();
        var seen = new HashSet<(string, RuleDirection)>();

        foreach (var item in imported)
        {
            var keyword = item.Keyword.Trim();

            if (KeywordProblem(keyword) is { } problem)
            {
                throw new AccountingTablesException($"Regra \"{keyword}\": {problem}");
            }

            if (!seen.Add((TextNormalizer.Words(keyword), item.Direction)))
            {
                throw new AccountingTablesException($"A regra \"{keyword}\" aparece mais de uma vez.");
            }

            var account = accounts.FirstOrDefault(candidate => candidate.IsActive && SameCode(candidate.Code, item.AccountCode.Trim()))
                ?? throw new AccountingTablesException($"A regra \"{keyword}\" usa a conta \"{item.AccountCode}\", que não existe ou está inativa.");
            var existing = rules.FirstOrDefault(rule => TextNormalizer.Words(rule.Keyword) == TextNormalizer.Words(keyword) && rule.Direction == item.Direction);
            var incoming = new KeywordRule { Id = existing?.Id ?? 0, Keyword = keyword, Direction = item.Direction, AccountCode = account.Code };

            if (FindConflict(rules.Where(rule => rule.IsActive && !ReferenceEquals(rule, existing)), incoming) is { } conflict)
            {
                throw new AccountingTablesException($"A regra \"{keyword}\" conflita com a regra \"{conflict.Keyword}\" já existente para o mesmo tipo de movimento.");
            }

            if (existing is null)
            {
                rules.Add(incoming);
                changed.Add(incoming);
            }
            else if (existing.Keyword != keyword || existing.AccountCode != account.Code || !existing.IsActive)
            {
                existing.Keyword = keyword;
                existing.AccountCode = account.Code;
                existing.IsActive = true;
                changed.Add(existing);
            }
        }

        return changed;
    }

    private async Task<PostingAccounts> MergePostingAsync(List<LedgerAccount> accounts, AccountingImport import)
    {
        var current = await repository.GetPostingAccountsAsync();

        string Resolve(string? code, string fallback)
        {
            if (code is null)
            {
                return fallback;
            }

            var account = accounts.FirstOrDefault(candidate => candidate.IsActive && SameCode(candidate.Code, code.Trim()))
                ?? throw new AccountingTablesException($"A conta \"{code}\", indicada para os lançamentos, não existe ou está inativa.");

            return account.Code;
        }

        return new PostingAccounts(
            Resolve(import.BankAccount, current.Bank),
            Resolve(import.CustomersAccount, current.Customers),
            Resolve(import.SuppliersAccount, current.Suppliers));
    }

    private static KeywordRule? FindConflict(IEnumerable<KeywordRule> rules, KeywordRule candidate)
    {
        var keyword = TextNormalizer.Words(candidate.Keyword);

        return rules.FirstOrDefault(rule =>
            (candidate.Id == 0 || rule.Id != candidate.Id)
            && TextNormalizer.Words(rule.Keyword) == keyword
            && (rule.Direction == candidate.Direction || rule.Direction == RuleDirection.Both || candidate.Direction == RuleDirection.Both));
    }

    private static string? CodeProblem(string code) =>
        code.Length == 0 ? "Informe o código da conta."
        : code.Length > CodeMaxLength ? $"O código pode ter no máximo {CodeMaxLength} caracteres."
        : null;

    private static string? NameProblem(string name) =>
        name.Length == 0 ? "Informe o nome da conta."
        : name.Length > NameMaxLength ? $"O nome pode ter no máximo {NameMaxLength} caracteres."
        : null;

    private static string? KeywordProblem(string keyword) =>
        TextNormalizer.Words(keyword).Length == 0 ? "Informe uma palavra-chave com letras ou números."
        : keyword.Length > KeywordMaxLength ? $"A palavra-chave pode ter no máximo {KeywordMaxLength} caracteres."
        : null;

    private static bool SameCode(string first, string second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

    private static SaveResult Refuse(string message) => SaveResult.Failure([new ValidationError(string.Empty, message)]);

    private static string[] Terms(string search) => TextNormalizer.Normalize(search).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static bool Matches(string[] terms, string text)
    {
        var normalized = TextNormalizer.Normalize(text);

        return terms.All(term => normalized.Contains(term, StringComparison.Ordinal));
    }
}
