using ClosedXML.Excel;

namespace ContabilDesk.Core.Payroll;

public static class PayrollTemplate
{
    private const string MoneyFormat = "#,##0.00";

    private static readonly IReadOnlyList<(string Column, string Help)> Instructions =
    [
        (PayrollColumns.EmployeeName, "Obrigatório. Uma linha por funcionário."),
        (PayrollColumns.Salary, "Obrigatório. Salário mensal contratado."),
        (PayrollColumns.Overtime50Hours, "Quantidade de horas. Ex.: 10 ou 7,5."),
        (PayrollColumns.Overtime100Hours, "Quantidade de horas."),
        (PayrollColumns.Absences, "Dias descontados no mês."),
        (PayrollColumns.OtherEarnings, "Entram no bruto e nas bases de INSS, IRRF e FGTS."),
        (PayrollColumns.OtherDiscounts, "Saem só do líquido; não mudam as bases."),
        (PayrollColumns.TransportCost, "Custo das passagens no mês. Em branco: não usa vale-transporte."),
        (PayrollColumns.Dependents, "Quantidade de dependentes para o IRRF.")
    ];

    public static void Write(Stream target)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(PayrollColumns.SheetName);

        for (var index = 0; index < PayrollColumns.All.Count; index++)
        {
            var column = PayrollColumns.All[index];
            var header = sheet.Cell(1, index + 1);
            header.Value = column;
            header.Style.Font.Bold = true;
            sheet.Column(index + 1).Width = Math.Max(column.Length + 4, column == PayrollColumns.EmployeeName ? 36 : 14);

            if (column is PayrollColumns.Salary or PayrollColumns.OtherEarnings or PayrollColumns.OtherDiscounts or PayrollColumns.TransportCost)
            {
                sheet.Column(index + 1).Style.NumberFormat.Format = MoneyFormat;
            }
        }

        sheet.SheetView.FreezeRows(1);

        var help = workbook.Worksheets.Add("Instruções");
        help.Cell(1, 1).Value = "Coluna";
        help.Cell(1, 2).Value = "Como preencher";
        help.Row(1).Style.Font.Bold = true;

        for (var index = 0; index < Instructions.Count; index++)
        {
            help.Cell(index + 2, 1).Value = Instructions[index].Column;
            help.Cell(index + 2, 2).Value = Instructions[index].Help;
        }

        help.Column(1).Width = 36;
        help.Column(2).Width = 70;
        workbook.SaveAs(target);
    }
}
