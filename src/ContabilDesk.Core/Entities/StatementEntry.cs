namespace ContabilDesk.Core.Entities;

public sealed class StatementEntry
{
    public int Id { get; set; }

    public int DocumentId { get; set; }

    public int PeriodId { get; set; }

    public DateTime Date { get; set; }

    public string Description { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public StatementEntryKind Kind { get; set; }

    public string ExternalId { get; set; } = string.Empty;

    public StatementSource Source { get; set; }

    public bool IsUncertain { get; set; }

    public StatementClassification Classification { get; set; }

    public string Category { get; set; } = string.Empty;

    public string AccountCode { get; set; } = string.Empty;

    public int? InvoiceId { get; set; }

    public StatementEntry Clone() => (StatementEntry)MemberwiseClone();
}
