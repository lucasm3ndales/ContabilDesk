using System.Globalization;
using System.Text.RegularExpressions;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Accounting;

internal sealed partial class StatementLineParser(int defaultYear)
{
    private static readonly string[] CreditWords = ["RECEBIDO", "RECEBIDA", "RECEBIMENTO", "CREDITO", "DEPOSITO", "ESTORNO", "RENDIMENTO", "RESGATE"];
    private static readonly string[] DebitWords = ["PAGAMENTO", "PAGTO", "TARIFA", "DEBITO", "ENVIADO", "ENVIADA", "SAQUE", "COMPRA", "IMPOSTO", "BOLETO", "IOF", "JUROS"];
    private static readonly string[] MonthAbbreviations = ["JAN", "FEV", "MAR", "ABR", "MAI", "JUN", "JUL", "AGO", "SET", "OUT", "NOV", "DEZ"];

    [GeneratedRegex(@"^(?<day>\d{2})/(?<month>\d{2})(?:/(?<year>\d{4}))?\s+(?<rest>.+)$")]
    private static partial Regex DatedLinePattern();

    [GeneratedRegex(@"^(?<day>\d{2})\s+(?<rest>\S.*)$")]
    private static partial Regex DayLinePattern();

    [GeneratedRegex(@"\bMOVIMENTOS\s+(?<month>JAN|FEV|MAR|ABR|MAI|JUN|JUL|AGO|SET|OUT|NOV|DEZ)/(?<year>\d{4})\b", RegexOptions.IgnoreCase)]
    private static partial Regex MonthHeaderPattern();

    [GeneratedRegex(@"^NOME\s*:\s*(?<name>\S.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex NameLinePattern();

    [GeneratedRegex(@"(?<neg>-)?\s?(?:R\$\s?)?(?<value>\d{1,3}(?:\.\d{3})*,\d{2}|\d+,\d{2})(?<trail>-)?(?:\s?(?<marker>[CD])(?![A-Za-z]))?")]
    private static partial Regex AmountPattern();

    private readonly List<Movement> movements = [];
    private readonly List<DayBalance> dayBalances = [];
    private decimal? openingBalance;
    private int? headerYear;
    private int? headerMonth;
    private int? currentDay;
    private bool lastLineWasMovement;

    public IReadOnlyList<ParsedStatementEntry> Parse(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            ParseLine(line);
        }

        ResolveKinds();
        VerifyBalances();

        return movements
            .Select(movement => new ParsedStatementEntry(movement.Date, movement.Description, movement.Amount, movement.Kind, string.Empty, movement.IsUncertain))
            .ToList();
    }

    private void ParseLine(string line)
    {
        var normalized = TextNormalizer.Normalize(line);

        if (normalized.StartsWith("SALDO ANT", StringComparison.Ordinal))
        {
            CaptureOpeningBalance(line);
            lastLineWasMovement = false;
            return;
        }

        var header = MonthHeaderPattern().Match(line);

        if (header.Success)
        {
            headerMonth = Array.IndexOf(MonthAbbreviations, header.Groups["month"].Value.ToUpperInvariant()) + 1;
            headerYear = int.Parse(header.Groups["year"].Value, CultureInfo.InvariantCulture);
            currentDay = null;
            lastLineWasMovement = false;
            return;
        }

        var dated = DatedLinePattern().Match(line);

        if (dated.Success)
        {
            lastLineWasMovement = false;

            if (TryBuildDate(dated, out var datedDate))
            {
                ParseBody(datedDate, dated.Groups["rest"].Value, false);
            }

            return;
        }

        if (headerMonth is null || headerYear is null)
        {
            return;
        }

        var body = line;
        var dayLine = DayLinePattern().Match(line);

        if (dayLine.Success)
        {
            currentDay = int.Parse(dayLine.Groups["day"].Value, CultureInfo.InvariantCulture);
            body = dayLine.Groups["rest"].Value;
        }

        if (currentDay is null || !TryBuildDate(headerYear.Value, headerMonth.Value, currentDay.Value, out var date))
        {
            return;
        }

        var name = NameLinePattern().Match(body);

        if (name.Success)
        {
            AppendName(date, name.Groups["name"].Value);
            return;
        }

        ParseBody(date, body, true);
    }

    private void CaptureOpeningBalance(string line)
    {
        var amount = AmountPattern().Match(line);

        if (openingBalance is null && movements.Count == 0 && amount.Success && TryReadSignedValue(amount, out var balance))
        {
            openingBalance = balance;
        }
    }

    private void AppendName(DateTime date, string name)
    {
        if (!lastLineWasMovement || movements.Count == 0 || movements[^1].Date != date)
        {
            lastLineWasMovement = false;
            return;
        }

        movements[^1].Description = $"{movements[^1].Description} {Regex.Replace(name.Trim(), @"\s+", " ")}";
        lastLineWasMovement = false;
    }

    private void ParseBody(DateTime date, string text, bool recordBalance)
    {
        lastLineWasMovement = false;
        var amount = AmountPattern().Match(text);

        if (!amount.Success)
        {
            return;
        }

        var description = Regex.Replace(text[..amount.Index].Trim(), @"\s+", " ");
        var normalized = TextNormalizer.Normalize(description);

        if (description.Length == 0)
        {
            return;
        }

        if (normalized.StartsWith("SALDO", StringComparison.Ordinal))
        {
            if (recordBalance && TryReadSignedValue(amount, out var balance))
            {
                dayBalances.Add(new DayBalance(movements.Count, balance));
            }

            return;
        }

        if (!TryReadValue(amount, out var value))
        {
            return;
        }

        var marker = amount.Groups["marker"].Value;
        var isNegative = amount.Groups["neg"].Success || amount.Groups["trail"].Success;

        movements.Add(marker.Length > 0
            ? new Movement(date, description, normalized, value, marker == "C" ? StatementEntryKind.Credit : StatementEntryKind.Debit, SignSource.Marker)
            : isNegative
                ? new Movement(date, description, normalized, value, StatementEntryKind.Debit, SignSource.Negative)
                : new Movement(date, description, normalized, value, StatementEntryKind.Debit, SignSource.None));

        lastLineWasMovement = true;
    }

    private void ResolveKinds()
    {
        var unsignedMeansCredit = movements.Any(movement => movement.Source == SignSource.Negative) && movements.All(movement => movement.Source != SignSource.Marker);

        foreach (var movement in movements.Where(movement => movement.Source == SignSource.None))
        {
            movement.Kind = unsignedMeansCredit ? StatementEntryKind.Credit : Deduce(movement.Normalized);
            movement.IsUncertain = true;
        }
    }

    private void VerifyBalances()
    {
        var previous = openingBalance;
        var start = 0;

        foreach (var dayBalance in dayBalances)
        {
            var day = movements.Skip(start).Take(dayBalance.End - start).ToList();

            if (previous is not null && day.Sum(movement => movement.SignedAmount) == dayBalance.Balance - previous.Value)
            {
                day.ForEach(movement => movement.IsUncertain = false);
            }

            previous = dayBalance.Balance;
            start = dayBalance.End;
        }
    }

    private static StatementEntryKind Deduce(string normalized)
    {
        if (normalized.Contains("ESTORNO", StringComparison.Ordinal))
        {
            return StatementEntryKind.Credit;
        }

        if (DebitWords.Any(normalized.Contains))
        {
            return StatementEntryKind.Debit;
        }

        return CreditWords.Any(normalized.Contains) ? StatementEntryKind.Credit : StatementEntryKind.Debit;
    }

    private static bool TryReadValue(Match amount, out decimal value) =>
        decimal.TryParse(amount.Groups["value"].Value.Replace(".", string.Empty, StringComparison.Ordinal).Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);

    private static bool TryReadSignedValue(Match amount, out decimal value)
    {
        if (!TryReadValue(amount, out value))
        {
            return false;
        }

        if (amount.Groups["neg"].Success || amount.Groups["trail"].Success || amount.Groups["marker"].Value == "D")
        {
            value = -value;
        }

        return true;
    }

    private bool TryBuildDate(Match match, out DateTime date)
    {
        var yearText = match.Groups["year"].Value;

        return TryBuildDate(
            yearText.Length == 0 ? defaultYear : int.Parse(yearText, CultureInfo.InvariantCulture),
            int.Parse(match.Groups["month"].Value, CultureInfo.InvariantCulture),
            int.Parse(match.Groups["day"].Value, CultureInfo.InvariantCulture),
            out date);
    }

    private static bool TryBuildDate(int year, int month, int day, out DateTime date)
    {
        date = default;

        if (year is < 1 or > 9999 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
        {
            return false;
        }

        date = new DateTime(year, month, day);
        return true;
    }

    private enum SignSource
    {
        None,
        Negative,
        Marker
    }

    private sealed record DayBalance(int End, decimal Balance);

    private sealed class Movement(DateTime date, string description, string normalized, decimal amount, StatementEntryKind kind, SignSource source)
    {
        public DateTime Date { get; } = date;

        public string Description { get; set; } = description;

        public string Normalized { get; } = normalized;

        public decimal Amount { get; } = amount;

        public StatementEntryKind Kind { get; set; } = kind;

        public SignSource Source { get; } = source;

        public bool IsUncertain { get; set; }

        public decimal SignedAmount => Kind == StatementEntryKind.Credit ? Amount : -Amount;
    }
}
