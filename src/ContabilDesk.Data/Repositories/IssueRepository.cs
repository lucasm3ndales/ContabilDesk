using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Invoices;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Repositories;

public sealed class IssueRepository(IDbContextFactory<ContabilDeskContext> contextFactory) : IIssueRepository
{
    public async Task<IReadOnlyList<Issue>> ListAsync(int periodId)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        return await context.Issues.AsNoTracking().Where(issue => issue.PeriodId == periodId).OrderByDescending(issue => issue.Id).ToListAsync();
    }

    public async Task RemoveOpenAsync(int periodId, string code)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        await context.Issues.Where(issue => issue.PeriodId == periodId && issue.Code == code && !issue.IsReviewed && issue.Note == string.Empty).ExecuteDeleteAsync();
    }

    public async Task RemoveOpenByDocumentAsync(int documentId)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        await context.Issues.Where(issue => issue.DocumentId == documentId && !issue.IsReviewed && issue.Note == string.Empty).ExecuteDeleteAsync();
    }

    public async Task<Issue?> FindAsync(int id)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        return await context.Issues.AsNoTracking().FirstOrDefaultAsync(issue => issue.Id == id);
    }

    public async Task UpdateAsync(Issue issue)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        context.Issues.Update(issue);
        await context.SaveChangesAsync();
    }

    public async Task RemoveRangeAsync(IReadOnlyList<int> ids)
    {
        if (ids.Count == 0)
        {
            return;
        }

        await using var context = await contextFactory.CreateDbContextAsync();

        await context.Issues.Where(issue => ids.Contains(issue.Id)).ExecuteDeleteAsync();
    }

    public async Task AddAsync(Issue issue)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        context.Issues.Add(issue);
        await context.SaveChangesAsync();
    }
}
