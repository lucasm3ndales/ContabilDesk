using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Payroll;

public interface IPayrollRepository
{
    Task<IReadOnlyList<PayrollRecord>> ListAsync(int periodId);

    Task ReplaceAsync(int documentId, IReadOnlyList<PayrollRecord> records);
}
