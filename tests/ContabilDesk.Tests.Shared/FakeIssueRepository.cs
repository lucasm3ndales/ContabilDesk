using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Invoices;

namespace ContabilDesk.Tests.Shared;

public sealed class FakeIssueRepository : IIssueRepository
{
    private readonly List<Issue> _issues = [];
    private int _nextId = 1;

    public IReadOnlyList<Issue> Stored => _issues;

    public Task<IReadOnlyList<Issue>> ListAsync(int periodId) =>
        Task.FromResult<IReadOnlyList<Issue>>(_issues.Where(issue => issue.PeriodId == periodId).OrderByDescending(issue => issue.Id).Select(issue => issue.Clone()).ToList());

    public Task RemoveOpenAsync(int periodId, string code)
    {
        _issues.RemoveAll(issue => issue.PeriodId == periodId && issue.Code == code && issue.IsUntouched);
        return Task.CompletedTask;
    }

    public Task RemoveOpenByDocumentAsync(int documentId)
    {
        _issues.RemoveAll(issue => issue.DocumentId == documentId && issue.IsUntouched);
        return Task.CompletedTask;
    }

    public Task<Issue?> FindAsync(int id) => Task.FromResult(_issues.FirstOrDefault(issue => issue.Id == id)?.Clone());

    public Task UpdateAsync(Issue issue)
    {
        _issues[_issues.FindIndex(stored => stored.Id == issue.Id)] = issue.Clone();
        return Task.CompletedTask;
    }

    public Task RemoveRangeAsync(IReadOnlyList<int> ids)
    {
        _issues.RemoveAll(issue => ids.Contains(issue.Id));
        return Task.CompletedTask;
    }

    public Task AddAsync(Issue issue)
    {
        issue.Id = _nextId++;
        _issues.Add(issue.Clone());
        return Task.CompletedTask;
    }
}
