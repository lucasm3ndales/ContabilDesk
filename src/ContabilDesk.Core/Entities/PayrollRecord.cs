namespace ContabilDesk.Core.Entities;

public sealed class PayrollRecord
{
    public int Id { get; set; }

    public int PeriodId { get; set; }

    public int DocumentId { get; set; }

    public string EmployeeName { get; set; } = string.Empty;

    public decimal Salary { get; set; }

    public decimal Overtime50Hours { get; set; }

    public decimal Overtime100Hours { get; set; }

    public decimal Absences { get; set; }

    public decimal OtherEarnings { get; set; }

    public decimal OtherDiscounts { get; set; }

    public decimal TransportCost { get; set; }

    public int Dependents { get; set; }

    public decimal Overtime50Pay { get; set; }

    public decimal Overtime100Pay { get; set; }

    public decimal AbsenceAmount { get; set; }

    public decimal GrossPay { get; set; }

    public decimal Inss { get; set; }

    public decimal IrrfDeduction { get; set; }

    public bool UsesSimplifiedDiscount { get; set; }

    public decimal IrrfBase { get; set; }

    public decimal IrrfBeforeReduction { get; set; }

    public decimal IrrfReduction { get; set; }

    public decimal Irrf { get; set; }

    public decimal TransportVoucher { get; set; }

    public decimal Fgts { get; set; }

    public decimal NetPay { get; set; }

    public string TableValidity { get; set; } = string.Empty;

    public bool IsOutsideValidity { get; set; }

    public PayrollRecord Clone() => (PayrollRecord)MemberwiseClone();
}
