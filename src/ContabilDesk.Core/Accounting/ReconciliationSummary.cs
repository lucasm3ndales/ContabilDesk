namespace ContabilDesk.Core.Accounting;

public sealed record ReconciliationSummary(
    int Total,
    int CustomerReceipts,
    int SupplierPayments,
    int ByRule,
    int Unclassified,
    int JournalEntries,
    int KeptReviewed);
