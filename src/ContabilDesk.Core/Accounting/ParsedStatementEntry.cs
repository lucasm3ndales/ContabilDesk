using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Accounting;

public sealed record ParsedStatementEntry(
    DateTime Date,
    string Description,
    decimal Amount,
    StatementEntryKind Kind,
    string ExternalId,
    bool IsUncertain);

public sealed record StatementReadResult(IReadOnlyList<ParsedStatementEntry> Entries, string Error)
{
    public bool IsRead => Error.Length == 0;

    public static StatementReadResult Success(IReadOnlyList<ParsedStatementEntry> entries) => new(entries, string.Empty);

    public static StatementReadResult Failure(string error) => new([], error);
}
