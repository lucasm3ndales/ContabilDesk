using System.Globalization;

namespace ContabilDesk.UI.ViewModels;

public static class MoneyText
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("pt-BR");

    public static string Format(decimal value) => "R$ " + value.ToString("N2", Culture);
}
