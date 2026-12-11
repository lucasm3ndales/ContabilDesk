using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Accounting;

public interface IJournalRepository
{
    Task<IReadOnlyList<JournalEntry>> ListAsync(int periodId);

    Task<JournalEntry?> FindAsync(int id);

    Task AddRangeAsync(IReadOnlyList<JournalEntry> entries);

    Task UpdateAsync(JournalEntry entry);

    Task RemoveSuggestedAsync(int periodId);

    Task RemoveRangeAsync(IReadOnlyList<int> ids);
}
