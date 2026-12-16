using ContabilDesk.Core.Periods;

namespace ContabilDesk.Core.Payroll;

public sealed record InssBracket(decimal Ceiling, decimal Rate);

public sealed record IrrfBracket(decimal? Ceiling, decimal Rate, decimal Deduction);

public sealed record IrrfReduction(decimal FullIncomeLimit, decimal FullAmount, decimal PartialIncomeLimit, decimal PartialConstant, decimal PartialFactor);

public sealed record PayrollTable(
    YearMonth ValidityStart,
    YearMonth ValidityEnd,
    IReadOnlyList<InssBracket> Inss,
    IReadOnlyList<IrrfBracket> Irrf,
    decimal DependentDeduction,
    decimal SimplifiedDiscount,
    IrrfReduction Reduction,
    decimal MinimumWithholding,
    decimal FgtsRate,
    decimal TransportVoucherRate,
    decimal MonthlyHours,
    decimal MonthlyDays,
    decimal Overtime50Multiplier,
    decimal Overtime100Multiplier,
    decimal OvertimeAlertRate,
    IReadOnlyList<string> Sources)
{
    public bool Covers(YearMonth yearMonth) => ValidityStart.CompareTo(yearMonth) <= 0 && ValidityEnd.CompareTo(yearMonth) >= 0;

    public string Validity => $"{ValidityStart.Month:00}/{ValidityStart.Year} a {ValidityEnd.Month:00}/{ValidityEnd.Year}";
}

public sealed record PayrollTableSelection(PayrollTable Table, bool IsOutsideValidity)
{
    public static PayrollTableSelection Choose(IReadOnlyList<PayrollTable> tables, YearMonth yearMonth)
    {
        var covering = tables.FirstOrDefault(table => table.Covers(yearMonth));

        return covering is not null
            ? new PayrollTableSelection(covering, false)
            : new PayrollTableSelection(tables.OrderByDescending(table => table.ValidityStart).First(), true);
    }
}
