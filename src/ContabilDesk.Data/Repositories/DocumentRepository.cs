using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Repositories;

public sealed class DocumentRepository(IDbContextFactory<ContabilDeskContext> contextFactory) : IDocumentRepository
{
    public async Task<IReadOnlyList<Document>> ListAsync(int periodId, bool trashedOnly)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        return await context.Documents
            .AsNoTracking()
            .Where(document => document.PeriodId == periodId && (document.Status == DocumentStatus.Trashed) == trashedOnly)
            .OrderByDescending(document => document.Id)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Document>> ListTrashedAsync()
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        return await context.Documents
            .AsNoTracking()
            .Where(document => document.Status == DocumentStatus.Trashed)
            .OrderByDescending(document => document.Id)
            .ToListAsync();
    }

    public async Task<Document?> FindAsync(int id)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        return await context.Documents.AsNoTracking().FirstOrDefaultAsync(document => document.Id == id);
    }

    public async Task<Document?> FindAsync(int periodId, string sha256Hash)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        return await context.Documents
            .AsNoTracking()
            .FirstOrDefaultAsync(document => document.PeriodId == periodId && document.Sha256Hash == sha256Hash);
    }

    public async Task AddAsync(Document document)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        context.Documents.Add(document);
        await context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Document document)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        context.Documents.Update(document);
        await context.SaveChangesAsync();
    }
}
