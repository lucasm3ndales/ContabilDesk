using System.Globalization;

namespace ContabilDesk.UI.ViewModels;

public static class MoneyText
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("pt-BR");

    public static string Format(decimal value) => "R$ " + value.ToString("N2", Culture);

    public static string Plain(decimal value) => value.ToString("0.00", Culture);
}
