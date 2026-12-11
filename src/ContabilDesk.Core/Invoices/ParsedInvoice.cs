using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Invoices;

public sealed record ParsedInvoice(
    DocumentKind Kind,
    string AccessKey,
    string Number,
    string Series,
    DateTime IssuedAt,
    string IssuerCnpj,
    string IssuerName,
    string RecipientCnpj,
    string RecipientName,
    decimal TotalAmount,
    decimal Icms,
    decimal Pis,
    decimal Cofins,
    decimal Iss,
    decimal Ibs,
    decimal Cbs,
    bool IsIssRetained,
    IReadOnlyList<ParsedInvoiceItem> Items);

public sealed record ParsedInvoiceItem(int Order, string Description, decimal Quantity, decimal UnitPrice, decimal TotalAmount, string Ncm, string Cfop);
