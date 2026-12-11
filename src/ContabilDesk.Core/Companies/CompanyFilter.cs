using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Companies;

public sealed record CompanyFilter(string? Search = null, TaxRegime? Regime = null, bool InactiveOnly = false);
