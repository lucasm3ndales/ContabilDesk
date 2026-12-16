using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;

namespace ContabilDesk.Tests.Shared;

public sealed class FakePeriodRepository : IPeriodRepository
{
    private readonly List<Period> _periods = [];
    private int _nextId = 1;

    public IReadOnlyList<Period> Stored => _periods;

    public Exception? FailWith { get; set; }

    public Task<Period?> FindAsync(int companyId, YearMonth yearMonth)
    {
        ThrowIfFailing();
        return Task.FromResult(_periods.FirstOrDefault(period => period.CompanyId == companyId && period.YearMonth == yearMonth)?.Clone());
    }

    public Task<IReadOnlyList<Period>> ListAsync()
    {
        ThrowIfFailing();
        return Task.FromResult<IReadOnlyList<Period>>(_periods.Select(period => period.Clone()).ToList());
    }

    public Task AddAsync(Period period)
    {
        ThrowIfFailing();
        period.Id = _nextId++;
        _periods.Add(period.Clone());
        return Task.CompletedTask;
    }

    private void ThrowIfFailing()
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }
    }
}
