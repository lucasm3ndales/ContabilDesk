namespace ContabilDesk.Core.Payroll;

public interface IPayrollTablesProvider
{
    Task<IReadOnlyList<PayrollTable>> LoadAsync();

    Task<IReadOnlyList<PayrollTable>> ImportAsync(string path);
}

public sealed class PayrollTablesException(string message) : Exception(message);
