using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Repositories;

public sealed class StatementRepository(IDbContextFactory<ContabilDeskContext> contextFactory) : IStatementRepository
{
    public async Task<IReadOnlyList<StatementEntry>> ListAsync(int periodId)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        var entries = await context.StatementEntries.AsNoTracking().Where(entry => entry.PeriodId == periodId).ToListAsync();

        return entries.OrderBy(entry => entry.Date).ThenBy(entry => entry.Id).ToList();
    }

    public async Task AddRangeAsync(IReadOnlyList<StatementEntry> entries)
    {
        if (entries.Count == 0)
        {
            return;
        }

        await using var context = await contextFactory.CreateDbContextAsync();

        context.StatementEntries.AddRange(entries);
        await context.SaveChangesAsync();
    }

    public async Task RemoveRangeAsync(IReadOnlyList<int> ids)
    {
        if (ids.Count == 0)
        {
            return;
        }

        await using var context = await contextFactory.CreateDbContextAsync();

        await context.StatementEntries.Where(entry => ids.Contains(entry.Id)).ExecuteDeleteAsync();
    }

    public async Task UpdateRangeAsync(IReadOnlyList<StatementEntry> entries)
    {
        if (entries.Count == 0)
        {
            return;
        }

        await using var context = await contextFactory.CreateDbContextAsync();

        context.StatementEntries.UpdateRange(entries);
        await context.SaveChangesAsync();
    }
}
