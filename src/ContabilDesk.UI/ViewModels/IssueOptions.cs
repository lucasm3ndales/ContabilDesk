using ContabilDesk.Core.Entities;

namespace ContabilDesk.UI.ViewModels;

public sealed record SeverityOption(IssueSeverity? Value, string Label)
{
    public static readonly SeverityOption Any = new(null, "Todas as gravidades");

    public static readonly IReadOnlyList<SeverityOption> Filter =
    [
        Any,
        new(IssueSeverity.High, "Alta"),
        new(IssueSeverity.Medium, "Média"),
        new(IssueSeverity.Low, "Baixa")
    ];

    public static string Describe(IssueSeverity severity) => Filter.First(option => option.Value == severity).Label;

    public override string ToString() => Label;
}

public sealed record AreaOption(IssueArea? Value, string Label)
{
    public static readonly AreaOption Any = new(null, "Todas as áreas");

    public static readonly IReadOnlyList<AreaOption> Filter =
    [
        Any,
        new(IssueArea.Accounting, "Contábil"),
        new(IssueArea.Fiscal, "Fiscal"),
        new(IssueArea.Payroll, "Folha"),
        new(IssueArea.General, "Geral")
    ];

    public static string Describe(IssueArea area) => Filter.First(option => option.Value == area).Label;

    public override string ToString() => Label;
}
