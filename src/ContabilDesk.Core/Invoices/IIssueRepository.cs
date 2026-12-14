using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Invoices;

public interface IIssueRepository
{
    Task<IReadOnlyList<Issue>> ListAsync(int periodId);

    Task<Issue?> FindAsync(int id);

    Task AddAsync(Issue issue);

    Task UpdateAsync(Issue issue);

    Task RemoveRangeAsync(IReadOnlyList<int> ids);

    Task RemoveOpenAsync(int periodId, string code);

    Task RemoveOpenByDocumentAsync(int documentId);
}
