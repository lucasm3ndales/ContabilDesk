using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed record DirectionOption(InvoiceDirection? Value, string Label)
{
    public static readonly DirectionOption Any = new(null, "Entradas e saídas");

    public static readonly IReadOnlyList<DirectionOption> Filter =
    [
        Any,
        new(InvoiceDirection.Incoming, "Somente entradas"),
        new(InvoiceDirection.Outgoing, "Somente saídas")
    ];

    public override string ToString() => Label;
}
