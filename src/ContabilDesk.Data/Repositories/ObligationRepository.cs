using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Obligations;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Repositories;

public sealed class ObligationRepository(IDbContextFactory<ContabilDeskContext> contextFactory) : IObligationRepository
{
    public async Task<IReadOnlyList<ObligationDelivery>> ListAsync(int periodId)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        return await context.ObligationDeliveries.AsNoTracking().Where(delivery => delivery.PeriodId == periodId).OrderBy(delivery => delivery.Id).ToListAsync();
    }

    public async Task SaveAsync(ObligationDelivery delivery)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        context.ObligationDeliveries.Update(delivery);
        await context.SaveChangesAsync();
    }
}
