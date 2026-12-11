using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Repositories;

public sealed class JournalRepository(IDbContextFactory<ContabilDeskContext> contextFactory) : IJournalRepository
{
    public async Task<IReadOnlyList<JournalEntry>> ListAsync(int periodId)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        var entries = await context.JournalEntries.AsNoTracking().Where(entry => entry.PeriodId == periodId).ToListAsync();

        return entries.OrderBy(entry => entry.Date).ThenBy(entry => entry.Id).ToList();
    }

    public async Task<JournalEntry?> FindAsync(int id)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        return await context.JournalEntries.AsNoTracking().FirstOrDefaultAsync(entry => entry.Id == id);
    }

    public async Task AddRangeAsync(IReadOnlyList<JournalEntry> entries)
    {
        if (entries.Count == 0)
        {
            return;
        }

        await using var context = await contextFactory.CreateDbContextAsync();

        context.JournalEntries.AddRange(entries);
        await context.SaveChangesAsync();
    }

    public async Task UpdateAsync(JournalEntry entry)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        context.JournalEntries.Update(entry);
        await context.SaveChangesAsync();
    }

    public async Task RemoveRangeAsync(IReadOnlyList<int> ids)
    {
        if (ids.Count == 0)
        {
            return;
        }

        await using var context = await contextFactory.CreateDbContextAsync();

        await context.JournalEntries.Where(entry => ids.Contains(entry.Id)).ExecuteDeleteAsync();
    }

    public async Task RemoveSuggestedAsync(int periodId)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        await context.JournalEntries.Where(entry => entry.PeriodId == periodId && entry.IsSuggested && !entry.IsReviewed).ExecuteDeleteAsync();
    }
}
