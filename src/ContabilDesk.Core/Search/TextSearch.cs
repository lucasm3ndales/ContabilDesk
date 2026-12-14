using System.Globalization;
using ContabilDesk.Core.Accounting;

namespace ContabilDesk.Core.Search;

public static class TextSearch
{
    public static bool Matches(string? search, IEnumerable<string> fields)
    {
        var terms = TextNormalizer.Normalize(search).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var normalized = fields.Select(TextNormalizer.Normalize).ToList();
        return terms.All(term => normalized.Any(field => field.Contains(term, StringComparison.Ordinal)));
    }

    public static IComparer<string> CreateOrder() =>
        StringComparer.Create(CultureInfo.CurrentCulture, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.NumericOrdering);
}
