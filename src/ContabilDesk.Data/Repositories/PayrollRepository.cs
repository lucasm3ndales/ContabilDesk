using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Payroll;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Repositories;

public sealed class PayrollRepository(IDbContextFactory<ContabilDeskContext> contextFactory) : IPayrollRepository
{
    public async Task<IReadOnlyList<PayrollRecord>> ListAsync(int periodId)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        return await context.PayrollRecords.AsNoTracking().Where(record => record.PeriodId == periodId).OrderBy(record => record.Id).ToListAsync();
    }

    public async Task ReplaceAsync(int documentId, IReadOnlyList<PayrollRecord> records)
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();

        await context.PayrollRecords.Where(record => record.DocumentId == documentId).ExecuteDeleteAsync();

        foreach (var record in records)
        {
            record.Id = 0;
        }

        context.PayrollRecords.AddRange(records);
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}
