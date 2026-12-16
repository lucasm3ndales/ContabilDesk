using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed record ObligationStatusOption(ObligationStatus? Value, string Label)
{
    public static readonly ObligationStatusOption Any = new(null, "Todas as situações");

    public static readonly IReadOnlyList<ObligationStatusOption> Choices =
    [
        new(ObligationStatus.Pending, "Pendente"),
        new(ObligationStatus.Delivered, "Entregue"),
        new(ObligationStatus.NotApplicable, "Não se aplica")
    ];

    public static readonly IReadOnlyList<ObligationStatusOption> Filter = [Any, .. Choices];

    public static ObligationStatusOption Find(ObligationStatus status) => Choices.First(option => option.Value == status);

    public override string ToString() => Label;
}
