using System.Globalization;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Accounting;

public static partial class PdfStatementReader
{
    public const long MaxSize = 20L * 1024 * 1024;
    public const string TooBigMessage = "PDF grande demais para leitura (mais de 20 MB).";
    public const string InvalidMessage = "PDF inválido ou protegido.";
    public const string NoTextMessage = "PDF sem texto (provavelmente escaneado). Use o OFX do banco.";
    public const string NoEntriesMessage = "Nenhum movimento reconhecido no PDF. Use o OFX do banco.";

    private static readonly string[] CreditWords = ["RECEBIDO", "RECEBIDA", "RECEBIMENTO", "CREDITO", "DEPOSITO", "ESTORNO", "RENDIMENTO", "RESGATE"];
    private static readonly string[] DebitWords = ["PAGAMENTO", "PAGTO", "TARIFA", "DEBITO", "ENVIADO", "ENVIADA", "SAQUE", "COMPRA", "IMPOSTO", "BOLETO", "IOF", "JUROS"];

    [GeneratedRegex(@"^(?<day>\d{2})/(?<month>\d{2})(?:/(?<year>\d{2}|\d{4}))?\s+(?<rest>.+)$")]
    private static partial Regex LinePattern();

    [GeneratedRegex(@"(?<neg>-)?\s?(?:R\$\s?)?(?<value>\d{1,3}(?:\.\d{3})*,\d{2}|\d+,\d{2})(?<trail>-)?(?:\s?(?<marker>[CD])(?![A-Za-z]))?")]
    private static partial Regex AmountPattern();

    public static StatementReadResult Read(Stream content, int defaultYear)
    {
        if (content.Length > MaxSize)
        {
            return StatementReadResult.Failure(TooBigMessage);
        }

        content.Position = 0;
        var lines = new List<string>();

        try
        {
            using var document = PdfDocument.Open(content);

            foreach (var page in document.GetPages())
            {
                lines.AddRange(ContentOrderTextExtractor.GetText(page).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return StatementReadResult.Failure(InvalidMessage);
        }

        if (lines.Count == 0)
        {
            return StatementReadResult.Failure(NoTextMessage);
        }

        var entries = lines.Select(line => ParseLine(line, defaultYear)).OfType<ParsedStatementEntry>().ToList();

        return entries.Count == 0 ? StatementReadResult.Failure(NoEntriesMessage) : StatementReadResult.Success(entries);
    }

    private static ParsedStatementEntry? ParseLine(string line, int defaultYear)
    {
        var match = LinePattern().Match(line);

        if (!match.Success || !TryBuildDate(match, defaultYear, out var date))
        {
            return null;
        }

        var rest = match.Groups["rest"].Value;
        var amount = AmountPattern().Match(rest);

        if (!amount.Success)
        {
            return null;
        }

        var description = Regex.Replace(rest[..amount.Index].Trim(), @"\s+", " ");
        var normalized = TextNormalizer.Normalize(description);

        if (description.Length == 0 || normalized.StartsWith("SALDO", StringComparison.Ordinal))
        {
            return null;
        }

        if (!decimal.TryParse(amount.Groups["value"].Value.Replace(".", string.Empty, StringComparison.Ordinal).Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
        {
            return null;
        }

        var marker = amount.Groups["marker"].Value;
        var isNegative = amount.Groups["neg"].Success || amount.Groups["trail"].Success;
        StatementEntryKind kind;
        var isUncertain = false;

        if (marker == "C" || marker == "D")
        {
            kind = marker == "C" ? StatementEntryKind.Credit : StatementEntryKind.Debit;
        }
        else if (isNegative)
        {
            kind = StatementEntryKind.Debit;
        }
        else
        {
            kind = Deduce(normalized);
            isUncertain = true;
        }

        return new ParsedStatementEntry(date, description, value, kind, string.Empty, isUncertain);
    }

    private static StatementEntryKind Deduce(string normalized)
    {
        if (DebitWords.Any(normalized.Contains))
        {
            return StatementEntryKind.Debit;
        }

        return CreditWords.Any(normalized.Contains) ? StatementEntryKind.Credit : StatementEntryKind.Debit;
    }

    private static bool TryBuildDate(Match match, int defaultYear, out DateTime date)
    {
        date = default;
        var yearText = match.Groups["year"].Value;
        var year = yearText.Length == 0 ? defaultYear : int.Parse(yearText, CultureInfo.InvariantCulture);

        if (yearText.Length == 2)
        {
            year += 2000;
        }

        var day = int.Parse(match.Groups["day"].Value, CultureInfo.InvariantCulture);
        var month = int.Parse(match.Groups["month"].Value, CultureInfo.InvariantCulture);

        if (year is < 1 or > 9999 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
        {
            return false;
        }

        date = new DateTime(year, month, day);
        return true;
    }
}
