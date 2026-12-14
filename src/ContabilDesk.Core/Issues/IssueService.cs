using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Invoices;

namespace ContabilDesk.Core.Issues;

public sealed class IssueService(IIssueRepository issues, IDocumentRepository documents)
{
    public const int NoteMaxLength = 500;

    public async Task<IReadOnlyList<Issue>> ListAsync(int periodId)
    {
        var all = await issues.ListAsync(periodId);
        var active = (await documents.ListAsync(periodId, trashedOnly: false)).Select(document => document.Id).ToHashSet();

        return all.Where(issue => issue.DocumentId is not { } id || active.Contains(id)).ToList();
    }

    public async Task SetReviewedAsync(int id, bool isReviewed)
    {
        var issue = await issues.FindAsync(id);

        if (issue is null || issue.IsReviewed == isReviewed)
        {
            return;
        }

        issue.IsReviewed = isReviewed;
        await issues.UpdateAsync(issue);
    }

    public async Task<SaveResult> SaveAsync(int id, bool isReviewed, string note)
    {
        var text = note.Trim();

        if (text.Length > NoteMaxLength)
        {
            return SaveResult.Failure([new ValidationError(nameof(Issue.Note), $"A observação aceita até {NoteMaxLength} caracteres.")]);
        }

        var issue = await issues.FindAsync(id);

        if (issue is null)
        {
            return SaveResult.Failure([new ValidationError(string.Empty, "Esta pendência não existe mais. Atualize a lista.")]);
        }

        issue.IsReviewed = isReviewed;
        issue.Note = text;
        await issues.UpdateAsync(issue);
        return SaveResult.Success();
    }
}
