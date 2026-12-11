using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.Tests.Shared;

public sealed class FakeStatementRepository : IStatementRepository
{
    private readonly List<StatementEntry> _entries = [];
    private int _nextId = 1;

    public IReadOnlyList<StatementEntry> Stored => _entries;

    public Task<IReadOnlyList<StatementEntry>> ListAsync(int periodId) =>
        Task.FromResult<IReadOnlyList<StatementEntry>>(_entries.Where(entry => entry.PeriodId == periodId).OrderBy(entry => entry.Date).ThenBy(entry => entry.Id).Select(entry => entry.Clone()).ToList());

    public Task AddRangeAsync(IReadOnlyList<StatementEntry> entries)
    {
        foreach (var entry in entries)
        {
            entry.Id = _nextId++;
            _entries.Add(entry.Clone());
        }

        return Task.CompletedTask;
    }

    public Task RemoveRangeAsync(IReadOnlyList<int> ids)
    {
        _entries.RemoveAll(entry => ids.Contains(entry.Id));
        return Task.CompletedTask;
    }

    public Task UpdateRangeAsync(IReadOnlyList<StatementEntry> entries)
    {
        foreach (var entry in entries)
        {
            _entries[_entries.FindIndex(stored => stored.Id == entry.Id)] = entry.Clone();
        }

        return Task.CompletedTask;
    }
}
