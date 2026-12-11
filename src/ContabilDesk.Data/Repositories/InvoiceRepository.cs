using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Invoices;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Repositories;

public sealed class InvoiceRepository(IDbContextFactory<ContabilDeskContext> contextFactory) : IInvoiceRepository
{
    public async Task<IReadOnlyList<Invoice>> ListAsync(int periodId)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        var invoices = await context.Invoices
            .AsNoTracking()
            .Include(invoice => invoice.Items)
            .Where(invoice => invoice.PeriodId == periodId)
            .ToListAsync();

        return invoices.OrderByDescending(invoice => invoice.IssuedAt).ThenByDescending(invoice => invoice.Id).ToList();
    }

    public async Task<Invoice?> FindAsync(int companyId, string accessKey)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        return await context.Invoices
            .AsNoTracking()
            .Include(invoice => invoice.Items)
            .FirstOrDefaultAsync(invoice => invoice.CompanyId == companyId && invoice.AccessKey == accessKey);
    }

    public async Task MoveAsync(int documentId, int periodId)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        await context.Invoices.Where(invoice => invoice.DocumentId == documentId).ExecuteUpdateAsync(setters => setters.SetProperty(invoice => invoice.PeriodId, periodId));
    }

    public async Task AddAsync(Invoice invoice)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        context.Invoices.Add(invoice);
        await context.SaveChangesAsync();
    }
}
