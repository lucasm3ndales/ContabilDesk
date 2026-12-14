using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Accounting;

public interface ILedgerRepository
{
    Task<IReadOnlyList<LedgerAccount>> ListAccountsAsync();

    Task<IReadOnlyList<KeywordRule>> ListRulesAsync();

    Task<PostingAccounts> GetPostingAccountsAsync();

    Task<bool> HasEntriesAsync(string accountCode);

    Task<int> CountCompaniesAsync(string accountCode);

    Task ApplyAsync(LedgerChanges changes);
}
