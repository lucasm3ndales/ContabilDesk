namespace ContabilDesk.Core.Entities;

public sealed class Document
{
    public int Id { get; set; }

    public int PeriodId { get; set; }

    public string OriginalName { get; set; } = string.Empty;

    public string StoredPath { get; set; } = string.Empty;

    public string Sha256Hash { get; set; } = string.Empty;

    public DocumentKind Kind { get; set; }

    public long Size { get; set; }

    public DateTime UploadedAt { get; set; }

    public DocumentStatus Status { get; set; }

    public DocumentStatus? PreviousStatus { get; set; }

    public string Message { get; set; } = string.Empty;

    public bool NeedsConference { get; set; }

    public Document Clone() => (Document)MemberwiseClone();
}
