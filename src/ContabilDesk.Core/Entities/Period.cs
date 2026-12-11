using ContabilDesk.Core.Periods;

namespace ContabilDesk.Core.Entities;

public sealed class Period
{
    public int Id { get; set; }

    public int CompanyId { get; set; }

    public YearMonth YearMonth { get; set; }

    public PeriodStatus Status { get; set; }

    public Period Clone() => (Period)MemberwiseClone();
}
