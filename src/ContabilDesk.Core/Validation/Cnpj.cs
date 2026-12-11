namespace ContabilDesk.Core.Validation;

public static class Cnpj
{
    public const int Length = 14;

    private const int BaseLength = 12;
    private static readonly int[] Weights = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return new string(value.Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
    }

    public static bool IsValid(string? value)
    {
        var cnpj = Normalize(value);

        if (cnpj.Length != Length)
        {
            return false;
        }

        if (!cnpj.Take(BaseLength).All(char.IsAsciiLetterOrDigit) || !cnpj.Skip(BaseLength).All(char.IsAsciiDigit))
        {
            return false;
        }

        if (cnpj.Distinct().Count() == 1)
        {
            return false;
        }

        return cnpj[BaseLength] == CheckDigit(cnpj, BaseLength)
            && cnpj[BaseLength + 1] == CheckDigit(cnpj, BaseLength + 1);
    }

    public static string Format(string? value)
    {
        var cnpj = Normalize(value);

        if (cnpj.Length != Length)
        {
            return value ?? string.Empty;
        }

        return $"{cnpj[..2]}.{cnpj[2..5]}.{cnpj[5..8]}/{cnpj[8..12]}-{cnpj[12..]}";
    }

    private static char CheckDigit(string cnpj, int count)
    {
        var weights = Weights.AsSpan(Weights.Length - count);
        var sum = 0;

        for (var index = 0; index < count; index++)
        {
            sum += (cnpj[index] - '0') * weights[index];
        }

        var remainder = sum % 11;
        var digit = remainder < 2 ? 0 : 11 - remainder;

        return (char)('0' + digit);
    }
}
