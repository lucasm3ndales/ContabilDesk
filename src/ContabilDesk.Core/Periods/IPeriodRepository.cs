using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Periods;

public interface IPeriodRepository
{
    Task<Period?> FindAsync(int companyId, YearMonth yearMonth);

    Task<IReadOnlyList<Period>> ListAsync();

    Task AddAsync(Period period);
}
