using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Payroll;

namespace ContabilDesk.Tests.Shared;

public sealed class FakePayrollRepository : IPayrollRepository
{
    private readonly List<PayrollRecord> _records = [];
    private int _nextId = 1;

    public IReadOnlyList<PayrollRecord> Stored => _records;

    public Exception? FailWith { get; set; }

    public Task<IReadOnlyList<PayrollRecord>> ListAsync(int periodId)
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }

        return Task.FromResult<IReadOnlyList<PayrollRecord>>(_records.Where(record => record.PeriodId == periodId).Select(record => record.Clone()).ToList());
    }

    public Task ReplaceAsync(int documentId, IReadOnlyList<PayrollRecord> records)
    {
        _records.RemoveAll(record => record.DocumentId == documentId);

        foreach (var record in records)
        {
            record.Id = _nextId++;
            _records.Add(record.Clone());
        }

        return Task.CompletedTask;
    }
}
