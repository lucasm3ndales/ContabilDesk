using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Accounting;

public sealed record PostingAccounts(string Bank, string Customers, string Suppliers)
{
    public static readonly PostingAccounts Empty = new(string.Empty, string.Empty, string.Empty);
}

public sealed record LedgerChanges(IReadOnlyList<LedgerAccount> Accounts, IReadOnlyList<KeywordRule> Rules, PostingAccounts? Posting = null);

public sealed record LedgerFilter(string Search = "", bool InactiveOnly = false);

public sealed record AccountingImport(
    IReadOnlyList<Account> Accounts,
    string? BankAccount,
    string? CustomersAccount,
    string? SuppliersAccount,
    IReadOnlyList<ClassificationRule> Rules);

public sealed record ImportSummary(int AccountsAdded, int AccountsUpdated, int RulesAdded, int RulesUpdated);

public interface IAccountingFiles
{
    Task<AccountingTables> LoadAsync();

    Task<AccountingImport> ReadAsync(IReadOnlyList<string> paths);
}
