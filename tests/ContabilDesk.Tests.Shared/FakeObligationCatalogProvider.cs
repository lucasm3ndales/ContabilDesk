using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Obligations;

namespace ContabilDesk.Tests.Shared;

public sealed class FakeObligationCatalogProvider : IObligationCatalogProvider
{
    private static readonly TaxRegime[] All = [TaxRegime.SimplesNacional, TaxRegime.LucroPresumido, TaxRegime.LucroReal];

    public ObligationCatalog Catalog { get; set; } = new(
    [
        new("pgdas-d", "PGDAS-D", IssueArea.Fiscal, [TaxRegime.SimplesNacional], null),
        new("esocial", "eSocial", IssueArea.Payroll, All, null),
        new("ecf", "ECF", IssueArea.Accounting, [TaxRegime.LucroPresumido, TaxRegime.LucroReal], null),
        new("defis", "DEFIS", IssueArea.Fiscal, [TaxRegime.SimplesNacional], 12)
    ], false);

    public Exception? FailWith { get; set; }

    public string? Imported { get; private set; }

    public Task<ObligationCatalog> LoadAsync() => FailWith is null ? Task.FromResult(Catalog) : throw FailWith;

    public Task<ObligationCatalog> ImportAsync(string path)
    {
        Imported = path;
        return LoadAsync();
    }
}
