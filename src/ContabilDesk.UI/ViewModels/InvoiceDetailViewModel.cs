using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed record TaxLine(string Name, string Amount);

public sealed class InvoiceDetailViewModel
{
    public InvoiceDetailViewModel(InvoiceRowViewModel row, Action close)
    {
        Row = row;
        CloseCommand = new RelayCommand(close);
        var invoice = row.Invoice;

        Taxes =
        [
            new("ICMS", MoneyText.Format(invoice.Icms)),
            new("PIS", MoneyText.Format(invoice.Pis)),
            new("COFINS", MoneyText.Format(invoice.Cofins)),
            new("ISS", MoneyText.Format(invoice.Iss) + (invoice.IsIssRetained ? " (retido)" : string.Empty)),
            new("IBS", MoneyText.Format(invoice.Ibs)),
            new("CBS", MoneyText.Format(invoice.Cbs))
        ];
        Table = new TableViewModel<InvoiceItemRowViewModel>(
            new Dictionary<string, Func<InvoiceItemRowViewModel, object>>
            {
                ["Item.Order"] = item => item.Item.Order,
                [nameof(InvoiceItemRowViewModel.Description)] = item => item.Description,
                [nameof(InvoiceItemRowViewModel.Ncm)] = item => item.Ncm,
                [nameof(InvoiceItemRowViewModel.Cfop)] = item => item.Cfop,
                ["Item.Quantity"] = item => item.Item.Quantity,
                ["Item.UnitPrice"] = item => item.Item.UnitPrice,
                ["Item.TotalAmount"] = item => item.Item.TotalAmount
            },
            item => [item.Description, item.Ncm, item.Cfop, item.TotalText, MoneyText.Plain(item.Item.TotalAmount)]);
        Table.Load(invoice.Items.OrderBy(item => item.Order).Select(item => new InvoiceItemRowViewModel(item)));
    }

    public InvoiceRowViewModel Row { get; }

    public IRelayCommand CloseCommand { get; }

    public string Title => $"{Row.KindText} nº {Row.NumberText}";

    public string Context => $"{Row.DirectionText} · emitida em {Row.IssuedText} · {Row.TotalText}";

    public string Issuer => Row.IssuerText;

    public string Recipient => Row.RecipientText;

    public bool HasAccessKey => Row.Invoice.AccessKey.All(char.IsAsciiDigit);

    public bool HasNoAccessKey => !HasAccessKey;

    public string LookupValue => HasAccessKey ? Row.Invoice.AccessKey : Row.Invoice.Number;

    public string LookupText => $"{(HasAccessKey ? "Chave de acesso" : "Número da nota")}: {LookupValue}";

    public string CopyLabel => HasAccessKey ? "Copiar chave de acesso" : "Copiar número da nota";

    public IReadOnlyList<TaxLine> Taxes { get; }

    public TableViewModel<InvoiceItemRowViewModel> Table { get; }

    public ObservableCollection<InvoiceItemRowViewModel> Rows => Table.Rows;

    public bool HasItems => Row.Invoice.Items.Count > 0;

    public bool HasNoItems => !HasItems;
}
