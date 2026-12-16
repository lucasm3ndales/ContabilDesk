using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Payroll;

public sealed record PayrollReadResult(IReadOnlyList<PayrollRecord> Records, IReadOnlyList<string> IgnoredColumns, string Error)
{
    public bool IsRead => Error.Length == 0;

    public static PayrollReadResult Failure(string error) => new([], [], error);
}
