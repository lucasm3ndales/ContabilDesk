using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Payroll;

public static class PayrollCalculator
{
    public static void Calculate(PayrollRecord record, PayrollTable table)
    {
        var hourly = record.Salary / table.MonthlyHours;

        record.Overtime50Pay = Round(hourly * table.Overtime50Multiplier * record.Overtime50Hours);
        record.Overtime100Pay = Round(hourly * table.Overtime100Multiplier * record.Overtime100Hours);
        record.AbsenceAmount = Round(record.Salary / table.MonthlyDays * record.Absences);
        record.GrossPay = Math.Max(0, record.Salary + record.Overtime50Pay + record.Overtime100Pay + record.OtherEarnings - record.AbsenceAmount);
        record.Inss = CalculateInss(record.GrossPay, table);
        CalculateIrrf(record, table);
        record.TransportVoucher = Round(Math.Min(record.Salary * table.TransportVoucherRate, record.TransportCost));
        record.Fgts = Round(record.GrossPay * table.FgtsRate);
        record.NetPay = record.GrossPay - record.Inss - record.Irrf - record.TransportVoucher - record.OtherDiscounts;
        record.TableValidity = table.Validity;
    }

    public static decimal CalculateInss(decimal grossPay, PayrollTable table)
    {
        var total = 0m;
        var floor = 0m;

        foreach (var bracket in table.Inss)
        {
            if (grossPay <= floor)
            {
                break;
            }

            total += (Math.Min(grossPay, bracket.Ceiling) - floor) * bracket.Rate;
            floor = bracket.Ceiling;
        }

        return Round(total);
    }

    public static void CalculateIrrf(PayrollRecord record, PayrollTable table)
    {
        var legal = record.Inss + record.Dependents * table.DependentDeduction;

        record.UsesSimplifiedDiscount = table.SimplifiedDiscount > legal;
        record.IrrfDeduction = record.UsesSimplifiedDiscount ? table.SimplifiedDiscount : legal;
        record.IrrfBase = Math.Max(0, record.GrossPay - record.IrrfDeduction);

        var bracket = table.Irrf.First(candidate => candidate.Ceiling is null || record.IrrfBase <= candidate.Ceiling);

        record.IrrfBeforeReduction = Math.Max(0, Round(record.IrrfBase * bracket.Rate - bracket.Deduction));
        record.IrrfReduction = Math.Min(record.IrrfBeforeReduction, CalculateReduction(record.GrossPay, table.Reduction));

        var due = record.IrrfBeforeReduction - record.IrrfReduction;
        record.Irrf = due <= table.MinimumWithholding ? 0 : due;
    }

    private static decimal CalculateReduction(decimal taxableIncome, IrrfReduction reduction)
    {
        if (taxableIncome <= reduction.FullIncomeLimit)
        {
            return reduction.FullAmount;
        }

        return taxableIncome <= reduction.PartialIncomeLimit
            ? Math.Max(0, Round(reduction.PartialConstant - reduction.PartialFactor * taxableIncome))
            : 0;
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
