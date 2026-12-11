using System.Globalization;
using System.Text;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Registry;

public sealed record CnpjRegistration(
    string LegalName,
    bool IsActive,
    string Situation,
    bool IsSimples,
    bool IsMei,
    IReadOnlyList<TaxRegimeEntry> TaxRegimeHistory,
    string Source)
{
    public RegimeSuggestion? SuggestRegime()
    {
        if (IsMei)
        {
            return new RegimeSuggestion(TaxRegime.SimplesNacional, "optante pelo Simples Nacional (MEI)");
        }

        if (IsSimples)
        {
            return new RegimeSuggestion(TaxRegime.SimplesNacional, "optante pelo Simples Nacional");
        }

        var latest = TaxRegimeHistory.OrderByDescending(entry => entry.Year).FirstOrDefault();

        if (latest is null)
        {
            return null;
        }

        return Normalize(latest.Form) switch
        {
            "LUCRO REAL" => new RegimeSuggestion(TaxRegime.LucroReal, $"ECF {latest.Year}"),
            "LUCRO PRESUMIDO" => new RegimeSuggestion(TaxRegime.LucroPresumido, $"ECF {latest.Year}"),
            _ => null
        };
    }

    private static string Normalize(string text)
    {
        var decomposed = text.Trim().ToUpperInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();

        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }
}
