using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Documents;

public sealed record DocumentImportResult(string FileName, DocumentImportOutcome Outcome, Document? Document, string Message)
{
    public bool IsAdded => Outcome == DocumentImportOutcome.Added;

    public bool NeedsAttention => Outcome != DocumentImportOutcome.Added || Document?.Status == DocumentStatus.Failed;
}
