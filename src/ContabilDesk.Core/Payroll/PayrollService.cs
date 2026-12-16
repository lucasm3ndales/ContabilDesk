using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.History;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Search;

namespace ContabilDesk.Core.Payroll;

public sealed record PayrollSummary(int Employees, int Spreadsheets, int Failed);

public sealed class PayrollService(
    IPayrollRepository records,
    IPayrollTablesProvider tables,
    IIssueRepository issues,
    IDocumentRepository documents,
    IDocumentStorage storage,
    HistoryService history,
    TimeProvider timeProvider) : IDocumentProcessor
{
    private const int MaxMessageLength = 300;
    private const int MaxDescriptionLength = 500;

    public bool CanProcess(DocumentKind kind) => kind == DocumentKind.Payroll;

    public async Task<IReadOnlyList<PayrollRecord>> ListAsync(int periodId)
    {
        var active = (await documents.ListAsync(periodId, trashedOnly: false)).Select(document => document.Id).ToHashSet();
        var all = await records.ListAsync(periodId);

        return all.Where(record => active.Contains(record.DocumentId))
            .OrderBy(record => record.EmployeeName, TextSearch.CreateOrder())
            .ToList();
    }

    public async Task<bool> HasSpreadsheetAsync(int periodId) => (await ListSpreadsheetsAsync(periodId)).Count > 0;

    public async Task<PayrollSummary> RecalculateAsync(Company company, Period period)
    {
        var started = history.Start();
        await tables.LoadAsync();
        var spreadsheets = await ListSpreadsheetsAsync(period.Id);
        var failed = 0;

        foreach (var document in spreadsheets)
        {
            await ProcessAsync(company, period, document);

            if (document.Status == DocumentStatus.Failed)
            {
                failed++;
            }
        }

        var summary = new PayrollSummary((await ListAsync(period.Id)).Count, spreadsheets.Count, failed);
        await history.RecordAsync(period.Id, RunKind.Payroll, $"Folha recalculada: {summary.Employees} funcionário(s), {summary.Spreadsheets} planilha(s), {summary.Failed} com erro", summary.Failed == 0, started);

        return summary;
    }

    public async Task ProcessAsync(Company company, Period period, Document document)
    {
        PayrollReadResult read;

        await using (var stream = await storage.OpenReadAsync(document.StoredPath))
        {
            read = PayrollReader.Read(stream);
        }

        if (!read.IsRead)
        {
            await FailAsync(document, read.Error);
            return;
        }

        PayrollTableSelection selection;

        try
        {
            selection = PayrollTableSelection.Choose(await tables.LoadAsync(), period.YearMonth);
        }
        catch (PayrollTablesException exception)
        {
            await FailAsync(document, $"{exception.Message} Corrija as tabelas e clique em Recalcular na tela Folha.");
            return;
        }

        foreach (var record in read.Records)
        {
            record.PeriodId = period.Id;
            record.DocumentId = document.Id;
            record.IsOutsideValidity = selection.IsOutsideValidity;
            PayrollCalculator.Calculate(record, selection.Table);
        }

        await records.ReplaceAsync(document.Id, read.Records);
        await issues.RemoveOpenByDocumentAsync(document.Id);
        await RaiseIssuesAsync(period, document, selection, read);

        document.Status = DocumentStatus.Validated;
        document.Message = $"{read.Records.Count} funcionário(s) calculado(s)";
        await documents.UpdateAsync(document);
    }

    public Task<string?> CheckMoveAsync(Document document) => Task.FromResult<string?>(null);

    public async Task MoveAsync(Company company, Period source, Period target, Document document)
    {
        await issues.RemoveOpenByDocumentAsync(document.Id);
        await ProcessAsync(company, target, document);
    }

    private async Task<IReadOnlyList<Document>> ListSpreadsheetsAsync(int periodId) =>
        (await documents.ListAsync(periodId, trashedOnly: false))
            .Where(document => document.Kind == DocumentKind.Payroll)
            .OrderBy(document => document.Id)
            .ToList();

    private async Task RaiseIssuesAsync(Period period, Document document, PayrollTableSelection selection, PayrollReadResult read)
    {
        var month = $"{period.YearMonth.Month:00}/{period.YearMonth.Year}";
        var file = document.OriginalName;

        if (selection.IsOutsideValidity)
        {
            await AddIssueAsync(period, document, PayrollIssueCodes.OutsideValidity, IssueSeverity.High,
                $"Folha ({file}): não há tabela para {month}. Foi usada a de {selection.Table.Validity}. Importe a tabela vigente em Configurações e recalcule.");
        }

        if (read.IgnoredColumns.Count > 0)
        {
            await AddIssueAsync(period, document, PayrollIssueCodes.IgnoredColumns, IssueSeverity.Medium,
                $"Folha ({file}): coluna(s) não usada(s) no cálculo: {string.Join(", ", read.IgnoredColumns)}.");
        }

        foreach (var record in read.Records)
        {
            var overtime = record.Overtime50Pay + record.Overtime100Pay;

            if (overtime > record.Salary * selection.Table.OvertimeAlertRate)
            {
                await AddIssueAsync(period, document, PayrollIssueCodes.HighOvertime, IssueSeverity.Medium,
                    $"{record.EmployeeName}: horas extras acima de {selection.Table.OvertimeAlertRate:P0} do salário em {month}, conferir.");
            }

            if (record.NetPay < 0)
            {
                await AddIssueAsync(period, document, PayrollIssueCodes.NegativeNetPay, IssueSeverity.High,
                    $"{record.EmployeeName}: os descontos passam do bruto em {month} (líquido negativo).");
            }
        }

        var withOvertime = read.Records.Count(record => record.Overtime50Hours > 0 || record.Overtime100Hours > 0);

        if (withOvertime > 0)
        {
            await AddIssueAsync(period, document, PayrollIssueCodes.WeeklyRest, IssueSeverity.Medium,
                $"Folha ({file}): {withOvertime} funcionário(s) com horas extras. O reflexo no descanso semanal (DSR) não é calculado; conferir.");
        }

        var withOtherEarnings = read.Records.Count(record => record.OtherEarnings > 0);

        if (withOtherEarnings > 0)
        {
            await AddIssueAsync(period, document, PayrollIssueCodes.OtherEarnings, IssueSeverity.Low,
                $"Folha ({file}): {withOtherEarnings} funcionário(s) com outros proventos, considerados tributáveis (INSS, IRRF e FGTS). Conferir.");
        }

        await RaiseRepeatedAsync(period, document, read);
    }

    private async Task RaiseRepeatedAsync(Period period, Document document, PayrollReadResult read)
    {
        var others = (await ListAsync(period.Id))
            .Where(record => record.DocumentId != document.Id)
            .Select(record => TextNormalizer.Normalize(record.EmployeeName))
            .ToHashSet();
        var repeated = read.Records
            .GroupBy(record => TextNormalizer.Normalize(record.EmployeeName))
            .Where(group => group.Count() > 1 || others.Contains(group.Key))
            .Select(group => group.First().EmployeeName);

        foreach (var name in repeated)
        {
            await AddIssueAsync(period, document, PayrollIssueCodes.RepeatedEmployee, IssueSeverity.High,
                $"{name} aparece mais de uma vez na folha do mês ({document.OriginalName}). Se uma planilha foi substituída, envie a antiga para a lixeira e recalcule.");
        }
    }

    private async Task AddIssueAsync(Period period, Document document, string code, IssueSeverity severity, string description)
    {
        var text = Truncate(description, MaxDescriptionLength);
        var existing = await issues.ListAsync(period.Id);

        if (existing.Any(issue => issue.Code == code && issue.Description == text))
        {
            return;
        }

        await issues.AddAsync(new Issue
        {
            PeriodId = period.Id,
            Area = IssueArea.Payroll,
            Severity = severity,
            Code = code,
            Description = text,
            DocumentId = document.Id,
            CreatedAt = timeProvider.GetLocalNow().DateTime
        });
    }

    private async Task FailAsync(Document document, string message)
    {
        await records.ReplaceAsync(document.Id, []);
        await issues.RemoveOpenByDocumentAsync(document.Id);
        document.Status = DocumentStatus.Failed;
        document.Message = Truncate(message, MaxMessageLength);
        await documents.UpdateAsync(document);
    }

    private static string Truncate(string text, int length) => text.Length > length ? text[..(length - 1)] + "…" : text;
}
