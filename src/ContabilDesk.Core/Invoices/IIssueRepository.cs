using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Invoices;

public interface IIssueRepository
{
    Task<IReadOnlyList<Issue>> ListAsync(int periodId);

    Task AddAsync(Issue issue);

    Task RemoveOpenAsync(int periodId, string code);

    Task RemoveOpenByDocumentAsync(int documentId);
}
