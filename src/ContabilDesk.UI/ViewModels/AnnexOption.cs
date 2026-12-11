using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed record AnnexOption(SimplesAnnex? Value, string Label)
{
    public static readonly AnnexOption None = new(null, "Não informado");

    public static readonly IReadOnlyList<AnnexOption> All =
    [
        None,
        new(SimplesAnnex.I, "Anexo I"),
        new(SimplesAnnex.II, "Anexo II"),
        new(SimplesAnnex.III, "Anexo III"),
        new(SimplesAnnex.IV, "Anexo IV"),
        new(SimplesAnnex.V, "Anexo V")
    ];

    public static AnnexOption Find(SimplesAnnex? annex) => All.First(option => option.Value == annex);

    public override string ToString() => Label;
}
