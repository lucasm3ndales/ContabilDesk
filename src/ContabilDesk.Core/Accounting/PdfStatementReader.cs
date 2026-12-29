using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace ContabilDesk.Core.Accounting;

public static class PdfStatementReader
{
    public const long MaxSize = 20L * 1024 * 1024;
    public const string TooBigMessage = "PDF grande demais para leitura (mais de 20 MB).";
    public const string InvalidMessage = "PDF inválido ou protegido.";
    public const string NoTextMessage = "PDF sem texto (provavelmente escaneado). Use o OFX do banco.";
    public const string NoEntriesMessage = "Nenhum movimento reconhecido no PDF. Use o OFX do banco.";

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

        var entries = new StatementLineParser(defaultYear).Parse(lines);

        return entries.Count == 0 ? StatementReadResult.Failure(NoEntriesMessage) : StatementReadResult.Success(entries);
    }
}
