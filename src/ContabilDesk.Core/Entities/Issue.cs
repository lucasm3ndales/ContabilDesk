namespace ContabilDesk.Core.Entities;

public sealed class Issue
{
    public int Id { get; set; }

    public int PeriodId { get; set; }

    public IssueArea Area { get; set; }

    public IssueSeverity Severity { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int? DocumentId { get; set; }

    public bool IsReviewed { get; set; }

    public string Note { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public int? StatementEntryId { get; set; }

    public bool IsUntouched => !IsReviewed && Note.Length == 0;

    public Issue Clone() => (Issue)MemberwiseClone();
}
