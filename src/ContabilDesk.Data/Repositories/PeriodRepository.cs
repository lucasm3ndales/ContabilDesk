using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Repositories;

public sealed class PeriodRepository(IDbContextFactory<ContabilDeskContext> contextFactory) : IPeriodRepository
{
    public async Task<Period?> FindAsync(int companyId, YearMonth yearMonth)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        return await context.Periods
            .AsNoTracking()
            .FirstOrDefaultAsync(period => period.CompanyId == companyId && period.YearMonth == yearMonth);
    }

    public async Task<IReadOnlyList<Period>> ListAsync()
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        return await context.Periods.AsNoTracking().ToListAsync();
    }

    public async Task AddAsync(Period period)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        context.Periods.Add(period);
        await context.SaveChangesAsync();
    }
}
