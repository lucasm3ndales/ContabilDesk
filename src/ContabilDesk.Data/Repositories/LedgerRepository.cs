using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Settings;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Repositories;

public sealed class LedgerRepository(IDbContextFactory<ContabilDeskContext> contextFactory) : ILedgerRepository
{
    public async Task<IReadOnlyList<LedgerAccount>> ListAccountsAsync()
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        return await context.LedgerAccounts.AsNoTracking().OrderBy(account => account.Id).ToListAsync();
    }

    public async Task<IReadOnlyList<KeywordRule>> ListRulesAsync()
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        return await context.KeywordRules.AsNoTracking().OrderBy(rule => rule.Id).ToListAsync();
    }

    public async Task<PostingAccounts> GetPostingAccountsAsync()
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        var keys = new[] { SettingKeys.BankAccount, SettingKeys.CustomersAccount, SettingKeys.SuppliersAccount };
        var values = await context.Settings.AsNoTracking().Where(setting => keys.Contains(setting.Key)).ToDictionaryAsync(setting => setting.Key, setting => setting.Value);

        return new PostingAccounts(
            values.GetValueOrDefault(SettingKeys.BankAccount, string.Empty),
            values.GetValueOrDefault(SettingKeys.CustomersAccount, string.Empty),
            values.GetValueOrDefault(SettingKeys.SuppliersAccount, string.Empty));
    }

    public async Task<bool> HasEntriesAsync(string accountCode)
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        return await context.JournalEntries.AnyAsync(entry => entry.DebitAccount == accountCode || entry.CreditAccount == accountCode)
            || await context.StatementEntries.AnyAsync(entry => entry.AccountCode == accountCode)
            || await context.Companies.AnyAsync(company => company.BankAccountCode == accountCode);
    }

    public async Task<int> CountCompaniesAsync(string accountCode)
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        return await context.Companies.CountAsync(company => company.IsActive && company.BankAccountCode == accountCode);
    }

    public async Task ApplyAsync(LedgerChanges changes)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        foreach (var account in changes.Accounts)
        {
            if (account.Id == 0)
            {
                context.LedgerAccounts.Add(account.Clone());
            }
            else
            {
                context.LedgerAccounts.Update(account.Clone());
            }
        }

        foreach (var rule in changes.Rules)
        {
            if (rule.Id == 0)
            {
                context.KeywordRules.Add(rule.Clone());
            }
            else
            {
                context.KeywordRules.Update(rule.Clone());
            }
        }

        if (changes.Posting is { } posting)
        {
            await SetAsync(context, SettingKeys.BankAccount, posting.Bank);
            await SetAsync(context, SettingKeys.CustomersAccount, posting.Customers);
            await SetAsync(context, SettingKeys.SuppliersAccount, posting.Suppliers);
        }

        await context.SaveChangesAsync();
    }

    private static async Task SetAsync(ContabilDeskContext context, string key, string value)
    {
        var setting = await context.Settings.FirstOrDefaultAsync(stored => stored.Key == key);

        if (setting is null)
        {
            context.Settings.Add(new Setting { Key = key, Value = value });
        }
        else
        {
            setting.Value = value;
        }
    }
}
