using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Registry;

public sealed record RegimeSuggestion(TaxRegime Regime, string Basis);
