using ContabilDesk.Core.Entities;
using ContabilDesk.Core.History;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Repositories;

public sealed class ProcessingRunRepository(IDbContextFactory<ContabilDeskContext> contextFactory) : IProcessingRunRepository
{
    public async Task<IReadOnlyList<ProcessingRun>> ListAsync(int limit)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        return await context.ProcessingRuns.AsNoTracking().OrderByDescending(run => run.Id).Take(limit).ToListAsync();
    }

    public async Task AddAsync(ProcessingRun run)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        context.ProcessingRuns.Add(run);
        await context.SaveChangesAsync();
    }
}
