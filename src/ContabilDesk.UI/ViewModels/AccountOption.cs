using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Search;

namespace ContabilDesk.UI.ViewModels;

public sealed record AccountOption(string Code, string Label)
{
    public static IReadOnlyList<AccountOption> List(IReadOnlyList<Account> accounts, params string[] current) => accounts
        .Where(account => account.IsActive || current.Contains(account.Code))
        .OrderBy(account => account.Code, TextSearch.CreateOrder())
        .Select(account => new AccountOption(account.Code, $"{account.Code} · {account.Name}{(account.IsActive ? string.Empty : " (inativa)")}"))
        .ToList();

    public override string ToString() => Label;
}
