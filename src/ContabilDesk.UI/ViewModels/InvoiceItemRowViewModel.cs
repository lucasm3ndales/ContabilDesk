using System.Globalization;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed class InvoiceItemRowViewModel(InvoiceItem item)
{
    public InvoiceItem Item { get; } = item;

    public string OrderText => Item.Order.ToString(CultureInfo.InvariantCulture);

    public string Description => Item.Description;

    public string Ncm => Item.Ncm;

    public string Cfop => Item.Cfop;

    public string QuantityText => Item.Quantity.ToString("#,##0.####", CultureInfo.CurrentCulture);

    public string UnitPriceText => MoneyText.Format(Item.UnitPrice);

    public string TotalText => MoneyText.Format(Item.TotalAmount);
}
