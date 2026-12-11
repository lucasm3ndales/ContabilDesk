using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.Tests.Shared;

public sealed class FakeJournalRepository : IJournalRepository
{
    private readonly List<JournalEntry> _entries = [];
    private int _nextId = 1;

    public IReadOnlyList<JournalEntry> Stored => _entries;

    public Task<IReadOnlyList<JournalEntry>> ListAsync(int periodId) =>
        Task.FromResult<IReadOnlyList<JournalEntry>>(_entries.Where(entry => entry.PeriodId == periodId).OrderBy(entry => entry.Date).ThenBy(entry => entry.Id).Select(entry => entry.Clone()).ToList());

    public Task<JournalEntry?> FindAsync(int id) => Task.FromResult(_entries.FirstOrDefault(entry => entry.Id == id)?.Clone());

    public Task AddRangeAsync(IReadOnlyList<JournalEntry> entries)
    {
        foreach (var entry in entries)
        {
            entry.Id = _nextId++;
            _entries.Add(entry.Clone());
        }

        return Task.CompletedTask;
    }

    public Task UpdateAsync(JournalEntry entry)
    {
        _entries[_entries.FindIndex(stored => stored.Id == entry.Id)] = entry.Clone();
        return Task.CompletedTask;
    }

    public Task RemoveRangeAsync(IReadOnlyList<int> ids)
    {
        _entries.RemoveAll(entry => ids.Contains(entry.Id));
        return Task.CompletedTask;
    }

    public Task RemoveSuggestedAsync(int periodId)
    {
        _entries.RemoveAll(entry => entry.PeriodId == periodId && entry.IsSuggested && !entry.IsReviewed);
        return Task.CompletedTask;
    }
}
