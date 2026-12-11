using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Accounting;

public interface IStatementRepository
{
    Task<IReadOnlyList<StatementEntry>> ListAsync(int periodId);

    Task AddRangeAsync(IReadOnlyList<StatementEntry> entries);

    Task UpdateRangeAsync(IReadOnlyList<StatementEntry> entries);

    Task RemoveRangeAsync(IReadOnlyList<int> ids);
}
