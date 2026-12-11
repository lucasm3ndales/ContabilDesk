namespace ContabilDesk.Core.Entities;

public sealed class JournalEntry
{
    public int Id { get; set; }

    public int PeriodId { get; set; }

    public DateTime Date { get; set; }

    public string DebitAccount { get; set; } = string.Empty;

    public string CreditAccount { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public string Description { get; set; } = string.Empty;

    public int? StatementEntryId { get; set; }

    public bool IsSuggested { get; set; } = true;

    public bool IsReviewed { get; set; }

    public string Note { get; set; } = string.Empty;

    public JournalEntry Clone() => (JournalEntry)MemberwiseClone();
}
