namespace ContabilDesk.Core.Invoices;

public sealed record InvoiceReadResult(ParsedInvoice? Invoice, string Error)
{
    public bool IsRead => Invoice is not null;

    public static InvoiceReadResult Success(ParsedInvoice invoice) => new(invoice, string.Empty);

    public static InvoiceReadResult Failure(string error) => new(null, error);
}
