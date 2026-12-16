using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.Tests.Shared;

public sealed class FakeDocumentRepository : IDocumentRepository
{
    private readonly List<Document> _documents = [];
    private int _nextId = 1;

    public IReadOnlyList<Document> Stored => _documents;

    public Exception? FailWith { get; set; }

    public Exception? FailUpdateWith { get; set; }

    public Task<IReadOnlyList<Document>> ListAsync(int periodId, bool trashedOnly)
    {
        ThrowIfFailing();
        var documents = _documents
            .Where(document => document.PeriodId == periodId && (document.Status == DocumentStatus.Trashed) == trashedOnly)
            .OrderByDescending(document => document.Id)
            .Select(document => document.Clone())
            .ToList();

        return Task.FromResult<IReadOnlyList<Document>>(documents);
    }

    public Task<IReadOnlyList<Document>> ListTrashedAsync()
    {
        ThrowIfFailing();
        return Task.FromResult<IReadOnlyList<Document>>(_documents.Where(document => document.Status == DocumentStatus.Trashed).OrderByDescending(document => document.Id).Select(document => document.Clone()).ToList());
    }

    public Task<Document?> FindAsync(int id)
    {
        ThrowIfFailing();
        return Task.FromResult(_documents.FirstOrDefault(document => document.Id == id)?.Clone());
    }

    public Task<Document?> FindAsync(int periodId, string sha256Hash)
    {
        ThrowIfFailing();
        return Task.FromResult(_documents.FirstOrDefault(document => document.PeriodId == periodId && document.Sha256Hash == sha256Hash)?.Clone());
    }

    public Task AddAsync(Document document)
    {
        ThrowIfFailing();
        document.Id = _nextId++;
        _documents.Add(document.Clone());
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Document document)
    {
        ThrowIfFailing();

        if (FailUpdateWith is not null)
        {
            throw FailUpdateWith;
        }

        var index = _documents.FindIndex(stored => stored.Id == document.Id);
        _documents[index] = document.Clone();
        return Task.CompletedTask;
    }

    private void ThrowIfFailing()
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }
    }
}
