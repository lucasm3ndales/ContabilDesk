using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Payroll;
using ContabilDesk.Core.Periods;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Payroll;

public class PayrollCalculatorTests
{
    private static readonly PayrollTable Table = PayrollSamples.Table2026;

    private static PayrollRecord Calculate(PayrollRecord record)
    {
        PayrollCalculator.Calculate(record, Table);
        return record;
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1621.00, 121.58)]
    [InlineData(2902.84, 236.94)]
    [InlineData(4354.27, 411.11)]
    [InlineData(8475.55, 988.09)]
    [InlineData(20000, 988.09)]
    public void CalculateInss_IsProgressiveAndStopsAtTheCeiling(double gross, double expected) =>
        PayrollCalculator.CalculateInss((decimal)gross, Table).Should().Be((decimal)expected);

    [Fact]
    public void CalculateIrrf_MatchesTheOfficialExampleWithPartialReduction()
    {
        var record = new PayrollRecord { GrossPay = 6000m, Inss = 649.60m };

        PayrollCalculator.CalculateIrrf(record, Table);

        record.UsesSimplifiedDiscount.Should().BeFalse();
        record.IrrfBase.Should().Be(5350.40m);
        record.IrrfBeforeReduction.Should().Be(562.63m);
        record.IrrfReduction.Should().Be(179.75m);
        record.Irrf.Should().Be(382.88m);
    }

    [Fact]
    public void Calculate_LeavesNoIncomeTaxUpToTheExemptionLimit()
    {
        var record = Calculate(new PayrollRecord { Salary = 5000m });

        record.UsesSimplifiedDiscount.Should().BeTrue();
        record.IrrfBase.Should().Be(4392.80m);
        record.IrrfBeforeReduction.Should().Be(312.89m);
        record.Irrf.Should().Be(0m);
    }

    [Fact]
    public void CalculateIrrf_GivesNoReductionAboveTheLimit()
    {
        var record = new PayrollRecord { GrossPay = 8000m, Inss = 921.51m };

        PayrollCalculator.CalculateIrrf(record, Table);

        record.IrrfReduction.Should().Be(0m);
        record.Irrf.Should().Be(record.IrrfBeforeReduction).And.BePositive();
    }

    [Fact]
    public void CalculateIrrf_UsesDependentsWhenBetterThanTheSimplifiedDiscount()
    {
        var record = new PayrollRecord { GrossPay = 6000m, Inss = 500m, Dependents = 2 };

        PayrollCalculator.CalculateIrrf(record, Table);

        record.UsesSimplifiedDiscount.Should().BeFalse();
        record.IrrfDeduction.Should().Be(879.18m);
    }

    [Theory]
    [InlineData(10.00, 0)]
    [InlineData(10.01, 10.01)]
    public void CalculateIrrf_WaivesSmallWithholding(double due, double expected)
    {
        var table = Table with { Irrf = [new IrrfBracket(null, 0m, -(decimal)due)], Reduction = new IrrfReduction(0m, 0m, 0m, 0m, 0m) };
        var record = new PayrollRecord { GrossPay = 3000m };

        PayrollCalculator.CalculateIrrf(record, table);

        record.Irrf.Should().Be((decimal)expected);
    }

    [Fact]
    public void Calculate_AddsOvertimeAndOtherEarningsAndDiscountsAbsences()
    {
        var record = Calculate(new PayrollRecord { Salary = 2200m, Overtime50Hours = 10m, Overtime100Hours = 5m, Absences = 3m, OtherEarnings = 100m });

        record.Overtime50Pay.Should().Be(150m);
        record.Overtime100Pay.Should().Be(100m);
        record.AbsenceAmount.Should().Be(220m);
        record.GrossPay.Should().Be(2330m);
        record.Fgts.Should().Be(186.40m);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(80, 80)]
    [InlineData(500, 120)]
    public void Calculate_DiscountsTransportUpToSixPercentOfTheSalary(double cost, double expected) =>
        Calculate(new PayrollRecord { Salary = 2000m, Overtime50Hours = 20m, TransportCost = (decimal)cost })
            .TransportVoucher.Should().Be((decimal)expected);

    [Fact]
    public void Calculate_NetPayTakesEveryDiscountButNotTheSeveranceFund()
    {
        var record = Calculate(new PayrollRecord { Salary = 6000m, OtherDiscounts = 50m, TransportCost = 200m });

        record.NetPay.Should().Be(record.GrossPay - record.Inss - record.Irrf - record.TransportVoucher - 50m);
        record.TableValidity.Should().Be("01/2026 a 12/2026");
    }

    [Fact]
    public void Choose_FallsBackToTheLatestTableAndSaysSo()
    {
        var older = Table with { ValidityStart = new YearMonth(2025, 1), ValidityEnd = new YearMonth(2025, 12) };

        PayrollTableSelection.Choose([older, Table], new YearMonth(2025, 6)).Should().Be(new PayrollTableSelection(older, false));
        PayrollTableSelection.Choose([older, Table], new YearMonth(2027, 1)).Should().Be(new PayrollTableSelection(Table, true));
    }
}
