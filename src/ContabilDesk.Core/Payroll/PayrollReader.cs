using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Accounting;

namespace ContabilDesk.Core.Payroll;

public static partial class PayrollReader
{
    public const int MaxRows = 2000;
    public const int EmployeeNameMaxLength = 150;
    public const string UnreadableMessage = "Não foi possível abrir a planilha. Salve de novo como .xlsx e envie outra vez.";
    public const string EmptyMessage = "A planilha não tem nenhum funcionário.";

    private const int MaxReportedErrors = 3;
    private const decimal MaxMoney = 10_000_000m;
    private const decimal MaxHours = 744m;
    private const decimal MaxDays = 30m;
    private const int MaxDependents = 30;

    public static PayrollReadResult Read(Stream content)
    {
        try
        {
            using var workbook = new XLWorkbook(content);
            var sheet = workbook.Worksheets.FirstOrDefault(candidate => Normalize(candidate.Name) == Normalize(PayrollColumns.SheetName))
                ?? workbook.Worksheets.First();

            return Read(sheet);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return PayrollReadResult.Failure(UnreadableMessage);
        }
    }

    private static PayrollReadResult Read(IXLWorksheet sheet)
    {
        var columns = new Dictionary<string, int>();
        var ignored = new Dictionary<int, string>();
        var lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;

        for (var number = 1; number <= lastColumn; number++)
        {
            var header = sheet.Cell(1, number).GetString().Trim();

            if (header.Length == 0)
            {
                continue;
            }

            var known = PayrollColumns.All.FirstOrDefault(column => Normalize(column) == Normalize(header));

            if (known is null)
            {
                ignored[number] = header;
            }
            else if (!columns.TryAdd(known, number))
            {
                return PayrollReadResult.Failure($"A coluna \"{header}\" aparece mais de uma vez.");
            }
        }

        if (!columns.ContainsKey(PayrollColumns.EmployeeName) || !columns.ContainsKey(PayrollColumns.Salary))
        {
            return PayrollReadResult.Failure($"A primeira linha precisa ter as colunas \"{PayrollColumns.EmployeeName}\" e \"{PayrollColumns.Salary}\". Use a planilha modelo da tela Folha.");
        }

        if (lastRow - 1 > MaxRows)
        {
            return PayrollReadResult.Failure($"A planilha passa de {MaxRows} linhas.");
        }

        var records = new List<PayrollRecord>();
        var errors = new List<string>();

        for (var number = 2; number <= lastRow; number++)
        {
            if (columns.Values.All(column => sheet.Cell(number, column).IsEmpty()))
            {
                continue;
            }

            var row = new RowReader(sheet, number, columns, errors);
            var record = new PayrollRecord
            {
                EmployeeName = row.Name(),
                Salary = row.Number(PayrollColumns.Salary, MaxMoney),
                Overtime50Hours = row.Number(PayrollColumns.Overtime50Hours, MaxHours),
                Overtime100Hours = row.Number(PayrollColumns.Overtime100Hours, MaxHours),
                Absences = row.Number(PayrollColumns.Absences, MaxDays),
                OtherEarnings = row.Number(PayrollColumns.OtherEarnings, MaxMoney),
                OtherDiscounts = row.Number(PayrollColumns.OtherDiscounts, MaxMoney),
                TransportCost = row.Number(PayrollColumns.TransportCost, MaxMoney),
                Dependents = row.Count(PayrollColumns.Dependents, MaxDependents)
            };

            if (record.Salary == 0)
            {
                row.Fail($"informe o {PayrollColumns.Salary.ToLowerInvariant()}");
            }

            records.Add(record);
        }

        if (errors.Count > 0)
        {
            var listed = string.Join("; ", errors.Take(MaxReportedErrors));
            return PayrollReadResult.Failure(errors.Count > MaxReportedErrors ? $"{listed}; e mais {errors.Count - MaxReportedErrors}." : $"{listed}.");
        }

        if (records.Count == 0)
        {
            return PayrollReadResult.Failure(EmptyMessage);
        }

        var filled = ignored
            .Where(column => Enumerable.Range(2, lastRow - 1).Any(row => !sheet.Cell(row, column.Key).IsEmpty()))
            .Select(column => column.Value)
            .ToList();

        return new PayrollReadResult(records, filled, string.Empty);
    }

    private static string Normalize(string text) => TextNormalizer.Normalize(Parentheses().Replace(text, string.Empty)).Trim();

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Parentheses();

    [GeneratedRegex(@"^(\d{1,3}(\.\d{3})+|\d+)(,\d{1,2})?$")]
    private static partial Regex BrazilianNumber();

    private sealed class RowReader(IXLWorksheet sheet, int number, Dictionary<string, int> columns, List<string> errors)
    {
        public void Fail(string message) => errors.Add($"Linha {number}: {message}");

        public string Name()
        {
            var name = sheet.Cell(number, columns[PayrollColumns.EmployeeName]).GetString().Trim();

            if (name.Length == 0)
            {
                Fail("informe o nome do funcionário");
            }
            else if (name.Length > EmployeeNameMaxLength)
            {
                Fail($"o nome passa de {EmployeeNameMaxLength} caracteres");
            }

            return name;
        }

        public int Count(string column, int maximum)
        {
            var value = Number(column, maximum);

            if (value != decimal.Truncate(value))
            {
                Fail($"{column}: use um número inteiro");
            }

            return (int)value;
        }

        public decimal Number(string column, decimal maximum)
        {
            if (!columns.TryGetValue(column, out var index))
            {
                return 0;
            }

            var cell = sheet.Cell(number, index);
            var value = cell.HasFormula ? cell.CachedValue : cell.Value;

            if (value.IsBlank)
            {
                if (cell.HasFormula)
                {
                    Fail($"{column}: a fórmula não tem valor calculado. Abra no Excel, salve e envie de novo");
                }

                return 0;
            }

            if (!TryRead(column, value, out var result))
            {
                Fail($"{column}: valor inválido");
                return 0;
            }

            if (result < 0 || result > maximum)
            {
                Fail($"{column}: use um valor entre 0 e {maximum.ToString("N0", CultureInfo.GetCultureInfo("pt-BR"))}");
                return 0;
            }

            return Math.Round(result, 2, MidpointRounding.AwayFromZero);
        }

        private static bool TryRead(string column, XLCellValue value, out decimal result)
        {
            result = 0;

            if (value.IsNumber)
            {
                var numeric = value.GetNumber();

                if (Math.Abs(numeric) > (double)MaxMoney * 10)
                {
                    return false;
                }

                result = (decimal)numeric;
                return true;
            }

            if (value.IsTimeSpan && column is PayrollColumns.Overtime50Hours or PayrollColumns.Overtime100Hours)
            {
                result = (decimal)value.GetTimeSpan().TotalHours;
                return true;
            }

            if (!value.IsText)
            {
                return false;
            }

            var text = value.GetText().Replace("R$", string.Empty).Trim();

            if (text.Length == 0)
            {
                return true;
            }

            return BrazilianNumber().IsMatch(text)
                && decimal.TryParse(text.Replace(".", string.Empty).Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out result);
        }
    }
}
