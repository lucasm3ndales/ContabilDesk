using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Obligations;

public sealed record ObligationDefinition(string Code, string Name, IssueArea Area, IReadOnlyList<TaxRegime> Regimes, int? AnnualMonth)
{
    public bool Applies(TaxRegime regime, int month) => Regimes.Contains(regime) && (AnnualMonth is null || AnnualMonth == month);
}

public sealed record ObligationCatalog(IReadOnlyList<ObligationDefinition> Definitions, bool IsExample);

public sealed class ObligationCatalogException(string message) : Exception(message);
