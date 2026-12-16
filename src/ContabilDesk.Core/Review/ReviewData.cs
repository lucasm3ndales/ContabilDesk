using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Review;

public sealed record ReviewData(
    Company Company,
    Period Period,
    DateTime GeneratedAt,
    IReadOnlyList<Document> Documents,
    IReadOnlyList<Invoice> Invoices,
    IReadOnlyList<StatementEntry> Statement,
    IReadOnlyList<JournalEntry> Journal,
    IReadOnlyList<PayrollRecord> Payroll,
    IReadOnlyList<Issue> Issues,
    IReadOnlyList<ObligationDelivery> Obligations,
    IReadOnlyDictionary<string, string> AccountNames);
