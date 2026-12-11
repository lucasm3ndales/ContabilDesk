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

        await context.Issues.Where(issue => issue.PeriodId == periodId && issue.Code == code && !issue.IsReviewed).ExecuteDeleteAsync();
    }

    public async Task RemoveOpenByDocumentAsync(int documentId)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        await context.Issues.Where(issue => issue.DocumentId == documentId && !issue.IsReviewed).ExecuteDeleteAsync();
    }

    public async Task AddAsync(Issue issue)
    {
        await using var context = await contextFactory.CreateDbContextAsync();

        context.Issues.Add(issue);
        await context.SaveChangesAsync();
    }
}
