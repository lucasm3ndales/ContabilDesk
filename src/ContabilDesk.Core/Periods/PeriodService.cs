using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Periods;

public sealed class PeriodService(IPeriodRepository repository)
{
    public async Task<Period> EnsureAsync(int companyId, YearMonth yearMonth)
    {
        var existing = await repository.FindAsync(companyId, yearMonth);

        if (existing is not null)
        {
            return existing;
        }

        var period = new Period { CompanyId = companyId, YearMonth = yearMonth, Status = PeriodStatus.Open };
        await repository.AddAsync(period);

        return period;
    }
}
