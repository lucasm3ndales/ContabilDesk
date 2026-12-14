namespace ContabilDesk.Core.Accounting;

public enum RuleDirection
{
    Both,
    Credit,
    Debit
}

public sealed record Account(string Code, string Name, bool IsActive = true);

public sealed record ClassificationRule(string Keyword, RuleDirection Direction, string AccountCode);

public sealed record AccountingTables(
    IReadOnlyList<Account> Accounts,
    string BankAccount,
    string CustomersAccount,
    string SuppliersAccount,
    IReadOnlyList<ClassificationRule> Rules);

public interface IAccountingTablesProvider
{
    Task<AccountingTables> LoadAsync();
}

public sealed class AccountingTablesException(string message) : Exception(message);
