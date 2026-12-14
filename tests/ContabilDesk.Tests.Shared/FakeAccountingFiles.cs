using ContabilDesk.Core.Accounting;

namespace ContabilDesk.Tests.Shared;

public sealed class FakeAccountingFiles : IAccountingFiles
{
    public AccountingTables Defaults { get; set; } = new FakeAccountingTablesProvider().Tables;

    public AccountingImport Import { get; set; } = new([], null, null, null, []);

    public Exception? FailWith { get; set; }

    public int Loads { get; private set; }

    public Task<AccountingTables> LoadAsync()
    {
        Loads++;
        return FailWith is null ? Task.FromResult(Defaults) : Task.FromException<AccountingTables>(FailWith);
    }

    public Task<AccountingImport> ReadAsync(IReadOnlyList<string> paths) =>
        FailWith is null ? Task.FromResult(Import) : Task.FromException<AccountingImport>(FailWith);
}
