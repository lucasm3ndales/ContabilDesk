namespace ContabilDesk.Core.Entities;

public sealed class ObligationDelivery
{
    public int Id { get; set; }

    public int PeriodId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public IssueArea Area { get; set; }

    public ObligationStatus Status { get; set; }

    public DateTime? DeliveredAt { get; set; }

    public string ReceiptName { get; set; } = string.Empty;

    public string ReceiptPath { get; set; } = string.Empty;

    public string Note { get; set; } = string.Empty;

    public ObligationDelivery Clone() => (ObligationDelivery)MemberwiseClone();
}
