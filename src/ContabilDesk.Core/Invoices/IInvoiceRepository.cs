using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Invoices;

public interface IInvoiceRepository
{
    Task<IReadOnlyList<Invoice>> ListAsync(int periodId);

    Task<Invoice?> FindAsync(int companyId, string accessKey);

    Task AddAsync(Invoice invoice);

    Task MoveAsync(int documentId, int periodId);
}
