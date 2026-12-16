using ContabilDesk.Core.Payroll;

namespace ContabilDesk.Tests.Shared;

public sealed class FakePayrollTablesProvider : IPayrollTablesProvider
{
    public IReadOnlyList<PayrollTable> Tables { get; set; } = [PayrollSamples.Table2026];

    public Exception? FailWith { get; set; }

    public List<string> Imported { get; } = [];

    public Task<IReadOnlyList<PayrollTable>> LoadAsync() => FailWith is null ? Task.FromResult(Tables) : throw FailWith;

    public Task<IReadOnlyList<PayrollTable>> ImportAsync(string path)
    {
        Imported.Add(path);
        return LoadAsync();
    }
}
