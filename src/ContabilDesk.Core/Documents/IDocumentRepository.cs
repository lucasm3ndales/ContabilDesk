using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Documents;

public interface IDocumentRepository
{
    Task<IReadOnlyList<Document>> ListAsync(int periodId, bool trashedOnly);

    Task<IReadOnlyList<Document>> ListTrashedAsync();

    Task<Document?> FindAsync(int id);

    Task<Document?> FindAsync(int periodId, string sha256Hash);

    Task AddAsync(Document document);

    Task UpdateAsync(Document document);
}
