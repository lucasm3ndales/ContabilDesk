using ClosedXML.Excel;
using ContabilDesk.Core.Payroll;
using ContabilDesk.Core.Periods;

namespace ContabilDesk.Tests.Shared;

public static class PayrollSamples
{
    public static readonly PayrollTable Table2026 = new(
        new YearMonth(2026, 1),
        new YearMonth(2026, 12),
        [new(1621.00m, 0.075m), new(2902.84m, 0.09m), new(4354.27m, 0.12m), new(8475.55m, 0.14m)],
        [new(2428.80m, 0m, 0m), new(2826.65m, 0.075m, 182.16m), new(3751.05m, 0.15m, 394.16m), new(4664.68m, 0.225m, 675.49m), new(null, 0.275m, 908.73m)],
        189.59m,
        607.20m,
        new IrrfReduction(5000m, 312.89m, 7350m, 978.62m, 0.133145m),
        10m,
        0.08m,
        0.06m,
        220m,
        30m,
        1.5m,
        2m,
        0.30m,
        ["Fonte de teste"]);

    public static byte[] Spreadsheet(params object?[][] rows) => Spreadsheet([.. PayrollColumns.All], rows);

    public static byte[] Spreadsheet(string[] headers, params object?[][] rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(PayrollColumns.SheetName);

        for (var column = 0; column < headers.Length; column++)
        {
            sheet.Cell(1, column + 1).Value = headers[column];
        }

        for (var row = 0; row < rows.Length; row++)
        {
            for (var column = 0; column < rows[row].Length; column++)
            {
                sheet.Cell(row + 2, column + 1).Value = rows[row][column] switch
                {
                    null => Blank.Value,
                    string text => text,
                    TimeSpan span => span,
                    bool flag => flag,
                    var number => Convert.ToDouble(number)
                };
            }
        }

        using var content = new MemoryStream();
        workbook.SaveAs(content);
        return content.ToArray();
    }
}
