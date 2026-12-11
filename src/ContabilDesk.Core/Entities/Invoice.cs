namespace ContabilDesk.Core.Entities;

public sealed class Invoice
{
    public int Id { get; set; }

    public int DocumentId { get; set; }

    public int CompanyId { get; set; }

    public int PeriodId { get; set; }

    public DocumentKind Kind { get; set; }

    public string AccessKey { get; set; } = string.Empty;

    public string Number { get; set; } = string.Empty;

    public string Series { get; set; } = string.Empty;

    public DateTime IssuedAt { get; set; }

    public string IssuerCnpj { get; set; } = string.Empty;

    public string IssuerName { get; set; } = string.Empty;

    public string RecipientCnpj { get; set; } = string.Empty;

    public string RecipientName { get; set; } = string.Empty;

    public decimal TotalAmount { get; set; }

    public decimal Icms { get; set; }

    public decimal Pis { get; set; }

    public decimal Cofins { get; set; }

    public decimal Iss { get; set; }

    public decimal Ibs { get; set; }

    public decimal Cbs { get; set; }

    public bool IsIssRetained { get; set; }

    public InvoiceDirection Direction { get; set; }

    public List<InvoiceItem> Items { get; set; } = [];

    public Invoice Clone()
    {
        var copy = (Invoice)MemberwiseClone();
        copy.Items = Items.Select(item => item.Clone()).ToList();
        return copy;
    }
}
