namespace ContabilDesk.Core.Payroll;

public static class PayrollColumns
{
    public const string SheetName = "Folha";

    public const string EmployeeName = "Funcionário";
    public const string Salary = "Salário base";
    public const string Overtime50Hours = "Horas extras 50% (horas)";
    public const string Overtime100Hours = "Horas extras 100% (horas)";
    public const string Absences = "Faltas (dias)";
    public const string OtherEarnings = "Outros proventos (R$)";
    public const string OtherDiscounts = "Outros descontos (R$)";
    public const string TransportCost = "Vale-transporte (custo no mês)";
    public const string Dependents = "Dependentes";

    public static readonly IReadOnlyList<string> All =
    [
        EmployeeName,
        Salary,
        Overtime50Hours,
        Overtime100Hours,
        Absences,
        OtherEarnings,
        OtherDiscounts,
        TransportCost,
        Dependents
    ];
}
