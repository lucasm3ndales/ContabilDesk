using ClosedXML.Excel;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Obligations;
using ContabilDesk.Core.Validation;

namespace ContabilDesk.Core.Review;

public static class ReviewWorkbook
{
    public const string SummarySheet = "RESUMO";
    public const string IssuesSheet = "PENDENCIAS";
    public const string InvoicesSheet = "NOTAS_FISCAIS";
    public const string StatementSheet = "EXTRATO";
    public const string JournalSheet = "LANCAMENTOS_SUGERIDOS";
    public const string PayrollSheet = "FOLHA";
    public const string ObligationsSheet = "CHECKLIST_OBRIGACOES";
    public const string ReviewedColumn = "Revisado (S/N)";
    public const string NoteColumn = "Observacao";

    private const string MoneyFormat = "#,##0.00";
    private const string DateFormat = "dd/mm/yyyy";
    private const int CellMaxLength = 32000;
    private const double MaxColumnWidth = 70;

    public static void Write(Stream target, ReviewData data)
    {
        using var workbook = new XLWorkbook();

        WriteSummary(workbook.Worksheets.Add(SummarySheet), data);
        WriteIssues(workbook.Worksheets.Add(IssuesSheet), data);
        WriteInvoices(workbook.Worksheets.Add(InvoicesSheet), data);
        WriteStatement(workbook.Worksheets.Add(StatementSheet), data);
        WriteJournal(workbook.Worksheets.Add(JournalSheet), data);
        WritePayroll(workbook.Worksheets.Add(PayrollSheet), data);
        WriteObligations(workbook.Worksheets.Add(ObligationsSheet), data);

        workbook.SaveAs(target);
    }

    private static void WriteSummary(IXLWorksheet sheet, ReviewData data)
    {
        var row = 0;

        void Line(string label, object value, string? format = null)
        {
            row++;
            sheet.Cell(row, 1).Value = label;
            sheet.Cell(row, 1).Style.Font.Bold = true;
            Set(sheet.Cell(row, 2), value);

            if (format is not null)
            {
                sheet.Cell(row, 2).Style.NumberFormat.Format = format;
            }
        }

        var outgoing = data.Invoices.Where(invoice => invoice.Direction == InvoiceDirection.Outgoing).ToList();
        var incoming = data.Invoices.Where(invoice => invoice.Direction == InvoiceDirection.Incoming).ToList();

        Line("Empresa", data.Company.LegalName.Trim());
        Line("CNPJ", Cnpj.Format(data.Company.Cnpj));
        Line("Regime", RegimeName(data.Company.TaxRegime));
        Line("Competência", $"{data.Period.YearMonth.Month:00}/{data.Period.YearMonth.Year}");
        Line("Gerada em", data.GeneratedAt.ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture));
        row++;
        Line("Arquivos", data.Documents.Count);
        Line("Arquivos com erro", data.Documents.Count(document => document.Status == DocumentStatus.Failed));
        Line("Notas de saída", outgoing.Count);
        Line("Total de saídas (R$)", outgoing.Sum(invoice => invoice.TotalAmount), MoneyFormat);
        Line("Notas de entrada", incoming.Count);
        Line("Total de entradas (R$)", incoming.Sum(invoice => invoice.TotalAmount), MoneyFormat);
        Line("Movimentos do extrato", data.Statement.Count);
        Line("Movimentos sem classificação", data.Statement.Count(entry => entry.Classification == StatementClassification.None));
        Line("Lançamentos", data.Journal.Count);
        Line("Lançamentos confirmados", data.Journal.Count(entry => entry.IsReviewed));
        Line("Funcionários na folha", data.Payroll.Count);
        Line("Folha bruta (R$)", data.Payroll.Sum(record => record.GrossPay), MoneyFormat);
        Line("Folha líquida (R$)", data.Payroll.Sum(record => record.NetPay), MoneyFormat);
        Line("INSS dos funcionários (R$)", data.Payroll.Sum(record => record.Inss), MoneyFormat);
        Line("IRRF (R$)", data.Payroll.Sum(record => record.Irrf), MoneyFormat);
        Line("FGTS (R$)", data.Payroll.Sum(record => record.Fgts), MoneyFormat);
        Line("Pendências altas em aberto", CountOpen(data, IssueSeverity.High));
        Line("Pendências médias em aberto", CountOpen(data, IssueSeverity.Medium));
        Line("Pendências baixas em aberto", CountOpen(data, IssueSeverity.Low));
        Line("Obrigações entregues", data.Obligations.Count(item => item.Status == ObligationStatus.Delivered));
        Line("Obrigações pendentes", data.Obligations.Count(item => item.Status == ObligationStatus.Pending));
        row++;
        sheet.Cell(row + 1, 1).Value = "Material para revisão do contador. O sistema não transmite nada ao governo; confira antes de entregar.";

        sheet.Column(1).Width = 32;
        sheet.Column(2).Width = 45;
        sheet.Column(2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
    }

    private static int CountOpen(ReviewData data, IssueSeverity severity) =>
        data.Issues.Count(issue => issue.Severity == severity && !issue.IsReviewed);

    private static void WriteIssues(IXLWorksheet sheet, ReviewData data)
    {
        var names = data.Documents.ToDictionary(document => document.Id, document => document.OriginalName);
        var rows = data.Issues
            .OrderBy(issue => issue.Severity)
            .ThenBy(issue => issue.Area)
            .ThenBy(issue => issue.Id)
            .Select(issue => new Row(
                [
                    SeverityName(issue.Severity),
                    AreaName(issue.Area),
                    issue.Description,
                    issue.DocumentId is { } id && names.TryGetValue(id, out var name) ? name : string.Empty
                ],
                issue.IsReviewed,
                issue.Note));

        WriteTable(sheet, ["Gravidade", "Área", "Descrição", "Arquivo"], rows);
    }

    private static void WriteInvoices(IXLWorksheet sheet, ReviewData data)
    {
        var rows = data.Invoices
            .OrderBy(invoice => invoice.IssuedAt)
            .ThenBy(invoice => invoice.Id)
            .Select(invoice => new Row(
                [
                    invoice.Direction == InvoiceDirection.Outgoing ? "Saída" : "Entrada",
                    KindName(invoice.Kind),
                    invoice.Number,
                    invoice.Series,
                    invoice.IssuedAt.Date,
                    invoice.IssuerCnpj.Length == 0 ? string.Empty : Cnpj.Format(invoice.IssuerCnpj),
                    invoice.IssuerName,
                    invoice.RecipientCnpj.Length == 0 ? string.Empty : Cnpj.Format(invoice.RecipientCnpj),
                    invoice.RecipientName,
                    invoice.TotalAmount,
                    invoice.Icms,
                    invoice.Pis,
                    invoice.Cofins,
                    invoice.Iss,
                    invoice.IsIssRetained ? "Sim" : "Não",
                    invoice.Ibs,
                    invoice.Cbs,
                    invoice.AccessKey
                ]));

        WriteTable(sheet, ["Tipo", "Documento", "Número", "Série", "Emissão", "CNPJ emitente", "Emitente", "CNPJ destinatário", "Destinatário", "Valor (R$)", "ICMS", "PIS", "COFINS", "ISS", "ISS retido", "IBS", "CBS", "Chave"], rows);
    }

    private static void WriteStatement(IXLWorksheet sheet, ReviewData data)
    {
        var rows = data.Statement.Select(entry => new Row(
            [
                entry.Date.Date,
                entry.Description,
                entry.Kind == StatementEntryKind.Credit ? "Crédito" : "Débito",
                entry.Amount,
                entry.Classification == StatementClassification.None ? ReconciliationService.UnclassifiedLabel : entry.Category,
                Account(data, entry.AccountCode),
                entry.Source == StatementSource.Pdf ? "PDF, conferir" : "OFX",
                entry.IsUncertain ? "Sim" : "Não"
            ]));

        WriteTable(sheet, ["Data", "Histórico", "Tipo", "Valor (R$)", "Classificação", "Conta", "Origem", "Sinal incerto"], rows);
    }

    private static void WriteJournal(IXLWorksheet sheet, ReviewData data)
    {
        var rows = data.Journal
            .OrderBy(entry => entry.Date)
            .ThenBy(entry => entry.Id)
            .Select(entry => new Row(
                [
                    entry.Date.Date,
                    Account(data, entry.DebitAccount),
                    Account(data, entry.CreditAccount),
                    entry.Amount,
                    entry.Description,
                    entry.IsSuggested ? "Sugerido" : "Editado"
                ],
                entry.IsReviewed,
                entry.Note));

        WriteTable(sheet, ["Data", "Débito", "Crédito", "Valor (R$)", "Histórico", "Origem"], rows);
    }

    private static void WritePayroll(IXLWorksheet sheet, ReviewData data)
    {
        var rows = data.Payroll.Select(record => new Row(
            [
                record.EmployeeName,
                record.Salary,
                record.Overtime50Pay + record.Overtime100Pay,
                record.OtherEarnings,
                record.AbsenceAmount,
                record.GrossPay,
                record.Inss,
                record.Irrf,
                record.TransportVoucher,
                record.OtherDiscounts,
                record.NetPay,
                record.Fgts,
                record.TableValidity,
                record.IsOutsideValidity ? "Sim" : "Não"
            ]));

        WriteTable(sheet, ["Funcionário", "Salário base", "Horas extras", "Outros proventos", "Faltas", "Bruto", "INSS", "IRRF", "Vale-transporte", "Outros descontos", "Líquido", "FGTS", "Tabela", "Fora da vigência"], rows);
    }

    private static void WriteObligations(IXLWorksheet sheet, ReviewData data)
    {
        var rows = data.Obligations.Select(item => new Row(
            [
                item.Name,
                AreaName(item.Area),
                ObligationService.Describe(item.Status),
                item.DeliveredAt is { } date ? date.Date : string.Empty,
                item.ReceiptName
            ],
            item.Status == ObligationStatus.Delivered,
            item.Note));

        WriteTable(sheet, ["Obrigação", "Área", "Situação", "Entregue em", "Recibo"], rows);
    }

    private sealed record Row(IReadOnlyList<object> Values, bool? IsReviewed = null, string Note = "");

    private static void WriteTable(IXLWorksheet sheet, IReadOnlyList<string> headers, IEnumerable<Row> rows)
    {
        var columns = headers.Append(ReviewedColumn).Append(NoteColumn).ToList();

        for (var index = 0; index < columns.Count; index++)
        {
            sheet.Cell(1, index + 1).Value = columns[index];
        }

        var line = 1;

        foreach (var row in rows)
        {
            line++;

            for (var index = 0; index < row.Values.Count; index++)
            {
                var cell = sheet.Cell(line, index + 1);
                Set(cell, row.Values[index]);

                if (row.Values[index] is decimal)
                {
                    cell.Style.NumberFormat.Format = MoneyFormat;
                }
                else if (row.Values[index] is DateTime)
                {
                    cell.Style.DateFormat.Format = DateFormat;
                }
            }

            if (row.IsReviewed is { } isReviewed)
            {
                sheet.Cell(line, headers.Count + 1).Value = isReviewed ? "S" : "N";
            }

            Set(sheet.Cell(line, headers.Count + 2), row.Note);
        }

        sheet.Row(1).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);
        sheet.Range(1, headers.Count + 1, Math.Max(line, 2), headers.Count + 2).Style.Fill.BackgroundColor = XLColor.LightYellow;
        sheet.Range(1, 1, Math.Max(line, 2), columns.Count).SetAutoFilter();

        for (var index = 0; index < columns.Count; index++)
        {
            var longest = Enumerable.Range(1, line).Max(number => sheet.Cell(number, index + 1).GetFormattedString().Length);
            sheet.Column(index + 1).Width = Math.Min(MaxColumnWidth, Math.Max(10, longest + 3));
        }
    }

    private static void Set(IXLCell cell, object value)
    {
        cell.Value = value switch
        {
            decimal number => number,
            int number => number,
            DateTime date => date,
            _ => Clean(value.ToString() ?? string.Empty)
        };
    }

    private static string Clean(string text)
    {
        var cleaned = new string(text.Where(character => !char.IsControl(character) || character is '\n' or '\t').ToArray());

        return cleaned.Length > CellMaxLength ? cleaned[..CellMaxLength] : cleaned;
    }

    private static string Account(ReviewData data, string code) =>
        data.AccountNames.TryGetValue(code, out var name) ? $"{code} · {name}" : code;

    private static string RegimeName(TaxRegime regime) => regime switch
    {
        TaxRegime.SimplesNacional => "Simples Nacional",
        TaxRegime.LucroPresumido => "Lucro Presumido",
        _ => "Lucro Real"
    };

    private static string SeverityName(IssueSeverity severity) => severity switch
    {
        IssueSeverity.High => "Alta",
        IssueSeverity.Medium => "Média",
        _ => "Baixa"
    };

    private static string AreaName(IssueArea area) => area switch
    {
        IssueArea.Accounting => "Contábil",
        IssueArea.Fiscal => "Fiscal",
        IssueArea.Payroll => "Folha",
        _ => "Geral"
    };

    private static string KindName(DocumentKind kind) => kind switch
    {
        DocumentKind.NFe => "NF-e",
        DocumentKind.NFCe => "NFC-e",
        _ => "NFS-e"
    };
}
