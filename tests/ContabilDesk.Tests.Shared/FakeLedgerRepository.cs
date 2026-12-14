using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.Tests.Shared;

public sealed class FakeLedgerRepository : ILedgerRepository
{
    private readonly List<LedgerAccount> _accounts = [];
    private readonly List<KeywordRule> _rules = [];
    private int _nextAccountId = 1;
    private int _nextRuleId = 1;

    public PostingAccounts Posting { get; private set; } = PostingAccounts.Empty;

    public IReadOnlyList<LedgerAccount> StoredAccounts => _accounts;

    public IReadOnlyList<KeywordRule> StoredRules => _rules;

    public Exception? FailWith { get; set; }

    public HashSet<string> EntryCodes { get; } = [];

    public Task<bool> HasEntriesAsync(string accountCode)
    {
        ThrowIfFailing();
        return Task.FromResult(EntryCodes.Contains(accountCode) || CompanyCodes.Contains(accountCode));
    }

    public List<string> CompanyCodes { get; } = [];

    public Task<int> CountCompaniesAsync(string accountCode)
    {
        ThrowIfFailing();
        return Task.FromResult(CompanyCodes.Count(code => code == accountCode));
    }

    public Task<IReadOnlyList<LedgerAccount>> ListAccountsAsync()
    {
        ThrowIfFailing();
        return Task.FromResult<IReadOnlyList<LedgerAccount>>(_accounts.Select(account => account.Clone()).ToList());
    }

    public Task<IReadOnlyList<KeywordRule>> ListRulesAsync()
    {
        ThrowIfFailing();
        return Task.FromResult<IReadOnlyList<KeywordRule>>(_rules.Select(rule => rule.Clone()).ToList());
    }

    public Task<PostingAccounts> GetPostingAccountsAsync()
    {
        ThrowIfFailing();
        return Task.FromResult(Posting);
    }

    public Task ApplyAsync(LedgerChanges changes)
    {
        ThrowIfFailing();

        foreach (var account in changes.Accounts)
        {
            var copy = account.Clone();

            if (copy.Id == 0)
            {
                copy.Id = _nextAccountId++;
                _accounts.Add(copy);
            }
            else
            {
                _accounts[_accounts.FindIndex(stored => stored.Id == copy.Id)] = copy;
            }
        }

        foreach (var rule in changes.Rules)
        {
            var copy = rule.Clone();

            if (copy.Id == 0)
            {
                copy.Id = _nextRuleId++;
                _rules.Add(copy);
            }
            else
            {
                _rules[_rules.FindIndex(stored => stored.Id == copy.Id)] = copy;
            }
        }

        Posting = changes.Posting ?? Posting;
        return Task.CompletedTask;
    }

    private void ThrowIfFailing()
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }
    }
}
