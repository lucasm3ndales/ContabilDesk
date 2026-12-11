using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Accounting;

public static partial class OfxReader
{
    public const long MaxSize = 20L * 1024 * 1024;
    public const string TooBigMessage = "OFX grande demais para leitura (mais de 20 MB).";
    public const string EmptyMessage = "Nenhum movimento encontrado no OFX.";

    [GeneratedRegex(@"<STMTTRN>(?<body>.*?)(?=</STMTTRN>|<STMTTRN>|</BANKTRANLIST>|</CCSTMTRS>|</STMTRS>|$)", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex TransactionPattern();

    [GeneratedRegex(@"<(?<tag>[A-Za-z0-9.]+)>(?<value>[^<\r\n]*)")]
    private static partial Regex TagPattern();

    public static StatementReadResult Read(Stream content)
    {
        if (content.Length > MaxSize)
        {
            return StatementReadResult.Failure(TooBigMessage);
        }

        content.Position = 0;
        using var memory = new MemoryStream();
        content.CopyTo(memory);
        var text = Decode(memory.ToArray());
        var entries = new List<ParsedStatementEntry>();

        foreach (Match transaction in TransactionPattern().Matches(text))
        {
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (Match tag in TagPattern().Matches(transaction.Groups["body"].Value))
            {
                fields.TryAdd(tag.Groups["tag"].Value, WebDecode(tag.Groups["value"].Value.Trim()));
            }

            var parsed = ParseTransaction(fields, out var error);

            if (parsed is null)
            {
                return StatementReadResult.Failure(error);
            }

            entries.Add(parsed);
        }

        return entries.Count == 0 ? StatementReadResult.Failure(EmptyMessage) : StatementReadResult.Success(entries);
    }

    private static ParsedStatementEntry? ParseTransaction(Dictionary<string, string> fields, out string error)
    {
        error = string.Empty;

        if (!fields.TryGetValue("DTPOSTED", out var postedText) || !TryParseDate(postedText, out var date))
        {
            error = $"Data inválida no extrato OFX: {(fields.TryGetValue("DTPOSTED", out var raw) ? raw : "ausente")}.";
            return null;
        }

        if (!fields.TryGetValue("TRNAMT", out var amountText)
            || !decimal.TryParse(amountText, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
        {
            error = $"Valor inválido no extrato OFX: {(fields.TryGetValue("TRNAMT", out var rawAmount) ? rawAmount : "ausente")}.";
            return null;
        }

        fields.TryGetValue("NAME", out var name);
        fields.TryGetValue("MEMO", out var memo);
        fields.TryGetValue("FITID", out var identifier);
        var description = string.Join(" - ", new[] { name, memo }.Where(part => !string.IsNullOrWhiteSpace(part)).Distinct(StringComparer.OrdinalIgnoreCase));

        return new ParsedStatementEntry(
            date,
            description,
            Math.Abs(amount),
            amount < 0 ? StatementEntryKind.Debit : StatementEntryKind.Credit,
            identifier ?? string.Empty,
            false);
    }

    private static bool TryParseDate(string text, out DateTime date)
    {
        date = default;

        return text.Length >= 8
            && DateTime.TryParseExact(text[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    private static string Decode(byte[] bytes)
    {
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes).TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }

    private static string WebDecode(string value) => value
        .Replace("&amp;", "&", StringComparison.OrdinalIgnoreCase)
        .Replace("&lt;", "<", StringComparison.OrdinalIgnoreCase)
        .Replace("&gt;", ">", StringComparison.OrdinalIgnoreCase);
}
