using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.History;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Issues;
using ContabilDesk.Core.Obligations;
using ContabilDesk.Core.Payroll;
using ContabilDesk.Core.Settings;

namespace ContabilDesk.Core.Review;

public sealed class ReviewExportService(
    DocumentService documents,
    InvoiceService invoices,
    ReconciliationService reconciliation,
    PayrollService payroll,
    IssueService issues,
    ObligationService obligations,
    IAccountingTablesProvider accounting,
    ISettingStore settings,
    HistoryService history,
    TimeProvider timeProvider)
{
    private const int NameMaxLength = 60;

    private static readonly char[] ForbiddenCharacters = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    public async Task<string> ExportAsync(Company company, Period period, string defaultFolder)
    {
        var started = history.Start();
        var data = await CollectAsync(company, period);
        using var content = new MemoryStream();
        ReviewWorkbook.Write(content, data);

        var configured = await settings.GetAsync(SettingKeys.OutputFolder);
        var folder = string.IsNullOrWhiteSpace(configured) ? defaultFolder : configured;
        Directory.CreateDirectory(folder);

        var path = await SaveAsync(folder, $"REVISAO_{SafeName(company.LegalName)}_{period.YearMonth}", content.ToArray(), data.GeneratedAt);
        await history.RecordAsync(period.Id, RunKind.ReviewExport, $"Planilha de revisão gerada: {Path.GetFileName(path)}", isSuccess: true, started);

        return path;
    }

    private async Task<ReviewData> CollectAsync(Company company, Period period)
    {
        IReadOnlyDictionary<string, string> accountNames = new Dictionary<string, string>();

        try
        {
            accountNames = (await accounting.LoadAsync()).Accounts
                .GroupBy(account => account.Code)
                .ToDictionary(group => group.Key, group => group.First().Name);
        }
        catch (AccountingTablesException)
        {
        }

        return new ReviewData(
            company,
            period,
            timeProvider.GetLocalNow().DateTime,
            await documents.ListAsync(period.Id, trashedOnly: false),
            await invoices.ListAsync(period.Id),
            await reconciliation.ListStatementAsync(period.Id),
            await reconciliation.ListJournalAsync(period.Id),
            await payroll.ListAsync(period.Id),
            await issues.ListAsync(period.Id),
            (await obligations.ListAsync(company, period)).Items,
            accountNames);
    }

    private static async Task<string> SaveAsync(string folder, string name, byte[] content, DateTime now)
    {
        var stamped = $"{name}_{now:yyyyMMdd-HHmmss}";

        for (var attempt = 0; ; attempt++)
        {
            var candidate = attempt switch
            {
                0 => name,
                1 => stamped,
                _ => $"{stamped}_{attempt}"
            };
            var path = Path.Combine(folder, candidate + ".xlsx");

            if (File.Exists(path))
            {
                continue;
            }

            await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await stream.WriteAsync(content);
            return path;
        }
    }

    private static string SafeName(string legalName)
    {
        var cleaned = new string(legalName.Trim()
                .Select(character => char.IsControl(character) || ForbiddenCharacters.Contains(character) || character == ' ' ? '_' : character)
                .ToArray())
            .Trim('.', '_');

        if (cleaned.Length > NameMaxLength)
        {
            cleaned = cleaned[..NameMaxLength].TrimEnd('.', '_');
        }

        return cleaned.Length == 0 ? "EMPRESA" : cleaned;
    }
}
