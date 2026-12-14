using ContabilDesk.Core.Accounting;

namespace ContabilDesk.UI.ViewModels;

public sealed record RuleDirectionOption(RuleDirection Value, string Label, string ShortLabel)
{
    public static readonly IReadOnlyList<RuleDirectionOption> All =
    [
        new(RuleDirection.Debit, "Débito (saída de dinheiro)", "Débito"),
        new(RuleDirection.Credit, "Crédito (entrada de dinheiro)", "Crédito"),
        new(RuleDirection.Both, "Débito e crédito", "Ambos")
    ];

    public static RuleDirectionOption Find(RuleDirection direction) => All.First(option => option.Value == direction);

    public override string ToString() => Label;
}
