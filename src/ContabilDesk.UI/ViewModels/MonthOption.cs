namespace ContabilDesk.UI.ViewModels;

public sealed record MonthOption(int Number, string Name)
{
    public static readonly IReadOnlyList<MonthOption> All =
    [
        new(1, "Janeiro"),
        new(2, "Fevereiro"),
        new(3, "Março"),
        new(4, "Abril"),
        new(5, "Maio"),
        new(6, "Junho"),
        new(7, "Julho"),
        new(8, "Agosto"),
        new(9, "Setembro"),
        new(10, "Outubro"),
        new(11, "Novembro"),
        new(12, "Dezembro")
    ];

    public override string ToString() => Name;
}
