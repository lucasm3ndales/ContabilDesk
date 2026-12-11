using System.Globalization;
using System.Text;

namespace ContabilDesk.Core.Accounting;

public static class TextNormalizer
{
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var lastWasSpace = false;

        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsWhiteSpace(character))
            {
                if (!lastWasSpace && builder.Length > 0)
                {
                    builder.Append(' ');
                }

                lastWasSpace = true;
                continue;
            }

            builder.Append(char.ToUpperInvariant(character));
            lastWasSpace = false;
        }

        return builder.ToString().TrimEnd();
    }

    public static string Words(string? text)
    {
        var normalized = Normalize(text);

        return string.Join(' ', new string(normalized.Select(character => char.IsLetterOrDigit(character) ? character : ' ').ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
