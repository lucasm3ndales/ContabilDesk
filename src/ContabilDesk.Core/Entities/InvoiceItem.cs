namespace ContabilDesk.Core.Entities;

public sealed class InvoiceItem
{
    public int Id { get; set; }

    public int InvoiceId { get; set; }

    public int Order { get; set; }

    public string Description { get; set; } = string.Empty;

    public decimal Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal TotalAmount { get; set; }

    public string Ncm { get; set; } = string.Empty;

    public string Cfop { get; set; } = string.Empty;

    public InvoiceItem Clone() => (InvoiceItem)MemberwiseClone();
}
