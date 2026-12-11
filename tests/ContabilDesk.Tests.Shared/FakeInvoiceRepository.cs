using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Invoices;

namespace ContabilDesk.Tests.Shared;

public sealed class FakeInvoiceRepository : IInvoiceRepository
{
    private readonly List<Invoice> _invoices = [];
    private int _nextId = 1;

    public IReadOnlyList<Invoice> Stored => _invoices;

    public Task<IReadOnlyList<Invoice>> ListAsync(int periodId) =>
        Task.FromResult<IReadOnlyList<Invoice>>(_invoices.Where(invoice => invoice.PeriodId == periodId).OrderByDescending(invoice => invoice.IssuedAt).Select(invoice => invoice.Clone()).ToList());

    public Task<Invoice?> FindAsync(int companyId, string accessKey) =>
        Task.FromResult(_invoices.FirstOrDefault(invoice => invoice.CompanyId == companyId && invoice.AccessKey == accessKey)?.Clone());

    public Task MoveAsync(int documentId, int periodId)
    {
        foreach (var invoice in _invoices.Where(invoice => invoice.DocumentId == documentId))
        {
            invoice.PeriodId = periodId;
        }

        return Task.CompletedTask;
    }

    public Task AddAsync(Invoice invoice)
    {
        invoice.Id = _nextId++;
        _invoices.Add(invoice.Clone());
        return Task.CompletedTask;
    }
}
