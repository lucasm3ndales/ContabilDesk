using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed record RegimeOption(TaxRegime? Value, string Label)
{
    public static readonly IReadOnlyList<RegimeOption> All =
    [
        new(TaxRegime.SimplesNacional, "Simples Nacional"),
        new(TaxRegime.LucroPresumido, "Lucro Presumido"),
        new(TaxRegime.LucroReal, "Lucro Real")
    ];

    public static readonly RegimeOption Any = new(null, "Todos os regimes");

    public static readonly IReadOnlyList<RegimeOption> Filter = [Any, .. All];

    public static RegimeOption Find(TaxRegime regime) => All.First(option => option.Value == regime);

    public override string ToString() => Label;
}
