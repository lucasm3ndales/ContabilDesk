namespace ContabilDesk.Core.Entities;

public sealed class Notification
{
    public int Id { get; set; }

    public NotificationKind Kind { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public bool IsRead { get; set; }

    public Notification Clone() => (Notification)MemberwiseClone();
}
