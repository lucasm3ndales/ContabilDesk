using System.Globalization;
using System.Text.RegularExpressions;

namespace ContabilDesk.UI.ViewModels;

public static class DecimalInput
{
    public static bool TryParse(string? text, bool allowGrouping, out decimal? value) =>
        TryParse(text, allowGrouping, CultureInfo.CurrentCulture, out value);

    public static bool TryParse(string? text, bool allowGrouping, CultureInfo culture, out decimal? value)
    {
        value = null;

        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        var format = culture.NumberFormat;
        var group = Regex.Escape(format.NumberGroupSeparator);
        var separator = Regex.Escape(format.NumberDecimalSeparator);
        var integer = allowGrouping ? $@"(?:\d+|\d{{1,3}}(?:{group}\d{{3}})+)" : @"\d+";

        if (!Regex.IsMatch(text.Trim(), $"^{integer}(?:{separator}\\d+)?$"))
        {
            return false;
        }

        if (!decimal.TryParse(text.Trim(), NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint, culture, out var parsed))
        {
            return false;
        }

        value = parsed;
        return true;
    }
}
