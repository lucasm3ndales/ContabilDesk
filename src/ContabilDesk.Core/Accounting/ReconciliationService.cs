using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Invoices;

namespace ContabilDesk.Core.Accounting;

public sealed class ReconciliationService(
    StatementService statements,
    IStatementRepository statementRepository,
    IJournalRepository journal,
    IIssueRepository issues,
    InvoiceService invoices,
    IAccountingTablesProvider tablesProvider,
    TimeProvider timeProvider)
{
    private static readonly System.Globalization.CultureInfo PtBr = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");

    public const string UnclassifiedLabel = "SEM CLASSIFICACAO";
    public const string CustomerReceiptLabel = "Recebimento de cliente";
    public const string SupplierPaymentLabel = "Pagamento a fornecedor";

    public async Task<IReadOnlyList<JournalEntry>> ListJournalAsync(int periodId) => await journal.ListAsync(periodId);

    public async Task<IReadOnlyList<StatementEntry>> ListStatementAsync(int periodId) => await statements.ListAsync(periodId);

    public async Task ConfirmAsync(int journalEntryId, bool isReviewed)
    {
        var entry = await journal.FindAsync(journalEntryId);

        if (entry is null || entry.IsReviewed == isReviewed)
        {
            return;
        }

        entry.IsReviewed = isReviewed;
        await journal.UpdateAsync(entry);
    }

    public async Task<ReconciliationSummary> RunAsync(Company company, Period period)
    {
        var tables = await tablesProvider.LoadAsync();
        var entries = (await statements.ListAsync(period.Id)).OrderBy(entry => entry.Date).ThenBy(entry => entry.Id).ToList();
        var allInvoices = await invoices.ListAsync(period.Id);
        var receivables = allInvoices.Where(invoice => invoice.Direction == InvoiceDirection.Outgoing).ToList();
        var payables = allInvoices.Where(invoice => invoice.Direction == InvoiceDirection.Incoming).ToList();
        var usedInvoices = new HashSet<int>();
        var rules = tables.Rules
            .Select((rule, index) => (Rule: rule, Index: index, Keyword: TextNormalizer.Words(rule.Keyword)))
            .OrderByDescending(item => item.Keyword.Length)
            .ThenBy(item => item.Index)
            .ToList();

        foreach (var entry in entries)
        {
            Classify(entry, tables, receivables, payables, usedInvoices, rules);
        }

        await statementRepository.UpdateRangeAsync(entries);

        var kept = await RebuildJournalAsync(period, tables, entries, allInvoices);
        await RebuildIssuesAsync(period, entries);

        return new ReconciliationSummary(
            entries.Count,
            entries.Count(entry => entry.Classification == StatementClassification.CustomerReceipt),
            entries.Count(entry => entry.Classification == StatementClassification.SupplierPayment),
            entries.Count(entry => entry.Classification == StatementClassification.Rule),
            entries.Count(entry => entry.Classification == StatementClassification.None),
            entries.Count(entry => entry.Classification != StatementClassification.None),
            kept);
    }

    private static void Classify(
        StatementEntry entry,
        AccountingTables tables,
        List<Invoice> receivables,
        List<Invoice> payables,
        HashSet<int> usedInvoices,
        List<(ClassificationRule Rule, int Index, string Keyword)> rules)
    {
        entry.Classification = StatementClassification.None;
        entry.Category = UnclassifiedLabel;
        entry.AccountCode = string.Empty;
        entry.InvoiceId = null;

        var isCredit = entry.Kind == StatementEntryKind.Credit;
        var match = isCredit
            ? FindInvoice(entry, receivables, usedInvoices, invoice => [invoice.TotalAmount, invoice.TotalAmount - (invoice.IsIssRetained ? invoice.Iss : 0m)])
            : FindInvoice(entry, payables, usedInvoices, invoice => [invoice.TotalAmount]);

        if (match is not null)
        {
            usedInvoices.Add(match.Id);
            entry.InvoiceId = match.Id;
            entry.Classification = isCredit ? StatementClassification.CustomerReceipt : StatementClassification.SupplierPayment;
            entry.Category = isCredit ? CustomerReceiptLabel : SupplierPaymentLabel;
            entry.AccountCode = isCredit ? tables.CustomersAccount : tables.SuppliersAccount;
            return;
        }

        var normalized = " " + TextNormalizer.Words(entry.Description) + " ";

        foreach (var (rule, _, keyword) in rules)
        {
            var fits = rule.Direction == RuleDirection.Both
                || (rule.Direction == RuleDirection.Credit) == isCredit;

            if (keyword.Length > 0 && fits && normalized.Contains(" " + keyword, StringComparison.Ordinal))
            {
                entry.Classification = StatementClassification.Rule;
                entry.Category = rule.Keyword.Trim();
                entry.AccountCode = rule.AccountCode;
                return;
            }
        }
    }

    private static Invoice? FindInvoice(StatementEntry entry, List<Invoice> candidates, HashSet<int> used, Func<Invoice, decimal[]> acceptedAmounts) =>
        candidates
            .Where(invoice => !used.Contains(invoice.Id) && acceptedAmounts(invoice).Contains(entry.Amount))
            .OrderBy(invoice => Math.Abs((invoice.IssuedAt.Date - entry.Date.Date).TotalDays))
            .ThenBy(invoice => invoice.Id)
            .FirstOrDefault();

    private async Task<int> RebuildJournalAsync(Period period, AccountingTables tables, List<StatementEntry> entries, IReadOnlyList<Invoice> allInvoices)
    {
        var existing = await journal.ListAsync(period.Id);
        var reviewedSources = existing.Where(item => item.IsReviewed && item.StatementEntryId is not null).Select(item => item.StatementEntryId!.Value).ToHashSet();

        await journal.RemoveSuggestedAsync(period.Id);

        var created = new List<JournalEntry>();

        foreach (var entry in entries.Where(entry => entry.Classification != StatementClassification.None && !reviewedSources.Contains(entry.Id)))
        {
            var invoice = entry.InvoiceId is null ? null : allInvoices.FirstOrDefault(candidate => candidate.Id == entry.InvoiceId);
            var isCredit = entry.Kind == StatementEntryKind.Credit;

            created.Add(new JournalEntry
            {
                PeriodId = period.Id,
                Date = entry.Date,
                DebitAccount = isCredit ? tables.BankAccount : entry.AccountCode,
                CreditAccount = isCredit ? entry.AccountCode : tables.BankAccount,
                Amount = entry.Amount,
                Description = Describe(entry, invoice),
                StatementEntryId = entry.Id,
                IsSuggested = true
            });
        }

        await journal.AddRangeAsync(created);

        return reviewedSources.Count;
    }

    private static string Describe(StatementEntry entry, Invoice? invoice)
    {
        if (invoice is null)
        {
            return $"{entry.Category}: {entry.Description}";
        }

        var party = entry.Kind == StatementEntryKind.Credit ? invoice.RecipientName : invoice.IssuerName;
        var label = entry.Kind == StatementEntryKind.Credit ? "Recebimento" : "Pagamento";

        return party.Length > 0 ? $"{label} da nota nº {invoice.Number} - {party}" : $"{label} da nota nº {invoice.Number}";
    }

    private async Task RebuildIssuesAsync(Period period, List<StatementEntry> entries)
    {
        await issues.RemoveOpenAsync(period.Id, StatementIssueCodes.Unclassified);
        var now = timeProvider.GetLocalNow().DateTime;

        foreach (var entry in entries.Where(entry => entry.Classification == StatementClassification.None))
        {
            await issues.AddAsync(new Issue
            {
                PeriodId = period.Id,
                Area = IssueArea.Accounting,
                Severity = IssueSeverity.Medium,
                Code = StatementIssueCodes.Unclassified,
                Description = $"{UnclassifiedLabel}: {entry.Date:dd/MM/yyyy} · {entry.Description} · R$ {entry.Amount.ToString("N2", PtBr)} ({(entry.Kind == StatementEntryKind.Credit ? "crédito" : "débito")}).",
                DocumentId = entry.DocumentId,
                CreatedAt = now
            });
        }
    }
}
