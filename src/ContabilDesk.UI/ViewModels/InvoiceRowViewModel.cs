using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Validation;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class InvoiceRowViewModel(Invoice invoice, Action<InvoiceRowViewModel> open)
{
    public Invoice Invoice { get; } = invoice;

    public string DirectionText => Invoice.Direction == InvoiceDirection.Incoming ? "Entrada" : "Saída";

    public string KindText => Invoice.Kind switch
    {
        DocumentKind.NFCe => "NFC-e",
        DocumentKind.NFSe => "NFS-e",
        _ => "NF-e"
    };

    public string NumberText => Invoice.Series.Length > 0 ? $"{Invoice.Number} / {Invoice.Series}" : Invoice.Number;

    public string IssuedText => Invoice.IssuedAt.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);

    public string IssuerText => Describe(Invoice.IssuerName, Invoice.IssuerCnpj);

    public string RecipientText => Describe(Invoice.RecipientName, Invoice.RecipientCnpj);

    public string TotalText => MoneyText.Format(Invoice.TotalAmount);

    public decimal TaxAmount => Invoice.Icms + Invoice.Pis + Invoice.Cofins + Invoice.Iss + Invoice.Ibs + Invoice.Cbs;

    public string TaxText => MoneyText.Format(TaxAmount);

    public string ItemsText => Invoice.Items.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);

    [RelayCommand]
    private void Open() => open(this);

    private static string Describe(string name, string cnpj) => cnpj.Length == 0
        ? "Pessoa física ou consumidor"
        : name.Length > 0 ? $"{name} · {Cnpj.Format(cnpj)}" : Cnpj.Format(cnpj);
}
