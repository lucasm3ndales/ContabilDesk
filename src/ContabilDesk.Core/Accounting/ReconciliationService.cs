using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.History;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Periods;

namespace ContabilDesk.Core.Accounting;

public sealed class ReconciliationService(
    StatementService statements,
    IStatementRepository statementRepository,
    IJournalRepository journal,
    IIssueRepository issues,
    InvoiceService invoices,
    IAccountingTablesProvider tablesProvider,
    IPeriodRepository periods,
    HistoryService history,
    TimeProvider timeProvider)
{
    public const int InvoiceWindowMonths = 3;
    private static readonly System.Globalization.CultureInfo PtBr = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");

    public const string UnclassifiedLabel = "SEM CLASSIFICACAO";
    public const string CustomerReceiptLabel = "Recebimento de cliente";
    public const string SupplierPaymentLabel = "Pagamento a fornecedor";
    public const int DescriptionMaxLength = 500;
    public const int NoteMaxLength = 500;

    private const string ConfirmedMessage = "O lançamento deste movimento está confirmado. Desfaça a confirmação na tela Lançamentos antes.";
    private const string MissingEntryMessage = "Este movimento não está mais nesta competência. Atualize a lista.";
    private const string MissingJournalMessage = "Este lançamento não existe mais. Atualize a lista.";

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

    public async Task<SaveResult> ClassifyAsync(Company company, Period period, int statementEntryId, string accountCode)
    {
        var tables = await LoadTablesAsync(company);
        var entry = await FindStatementAsync(period, statementEntryId);

        if (entry is null)
        {
            return Refuse(string.Empty, MissingEntryMessage);
        }

        var account = tables.Accounts.FirstOrDefault(candidate => candidate.IsActive && candidate.Code == accountCode);

        if (account is null)
        {
            return Refuse(nameof(StatementEntry.AccountCode), "Escolha a conta.");
        }

        if (accountCode == tables.BankAccount)
        {
            return Refuse(nameof(StatementEntry.AccountCode), "Escolha uma conta diferente da conta do banco.");
        }

        if (await IsConfirmedAsync(period, statementEntryId))
        {
            return Refuse(string.Empty, ConfirmedMessage);
        }

        entry.Classification = StatementClassification.Manual;
        entry.Category = account.Name;
        entry.AccountCode = account.Code;
        entry.InvoiceId = null;

        await statementRepository.UpdateRangeAsync([entry]);
        await RemoveJournalAsync(period, entry.Id);
        await journal.AddRangeAsync([BuildEntry(period, tables, entry, invoice: null)]);
        await RemoveUnclassifiedIssuesAsync(period, entry);

        return SaveResult.Success();
    }

    public async Task<SaveResult> UnclassifyAsync(Period period, int statementEntryId)
    {
        var entry = await FindStatementAsync(period, statementEntryId);

        if (entry is null)
        {
            return Refuse(string.Empty, MissingEntryMessage);
        }

        if (entry.Classification != StatementClassification.Manual)
        {
            return SaveResult.Success();
        }

        if (await IsConfirmedAsync(period, statementEntryId))
        {
            return Refuse(string.Empty, ConfirmedMessage);
        }

        entry.Classification = StatementClassification.None;
        entry.Category = UnclassifiedLabel;
        entry.AccountCode = string.Empty;

        await statementRepository.UpdateRangeAsync([entry]);
        await RemoveJournalAsync(period, entry.Id);
        await AddUnclassifiedIssueAsync(period, entry, await issues.ListAsync(period.Id));

        return SaveResult.Success();
    }

    public async Task<SaveResult> EditAsync(int journalEntryId, string debitAccount, string creditAccount, string description, string note)
    {
        var entry = await journal.FindAsync(journalEntryId);

        if (entry is null)
        {
            return Refuse(string.Empty, MissingJournalMessage);
        }

        if (entry.IsReviewed)
        {
            return Refuse(string.Empty, "Este lançamento está confirmado. Desfaça a confirmação antes de editar.");
        }

        var tables = await tablesProvider.LoadAsync();
        var active = tables.Accounts.Where(account => account.IsActive).Select(account => account.Code).ToHashSet();
        var text = description.Trim();
        var remark = note.Trim();
        var errors = new List<ValidationError>();

        if (debitAccount.Length == 0 || (debitAccount != entry.DebitAccount && !active.Contains(debitAccount)))
        {
            errors.Add(new ValidationError(nameof(JournalEntry.DebitAccount), "Escolha a conta de débito."));
        }

        if (creditAccount.Length == 0 || (creditAccount != entry.CreditAccount && !active.Contains(creditAccount)))
        {
            errors.Add(new ValidationError(nameof(JournalEntry.CreditAccount), "Escolha a conta de crédito."));
        }
        else if (creditAccount == debitAccount)
        {
            errors.Add(new ValidationError(nameof(JournalEntry.CreditAccount), "Débito e crédito precisam ser contas diferentes."));
        }

        if (text.Length == 0)
        {
            errors.Add(new ValidationError(nameof(JournalEntry.Description), "Informe o histórico."));
        }
        else if (text.Length > DescriptionMaxLength)
        {
            errors.Add(new ValidationError(nameof(JournalEntry.Description), $"O histórico aceita até {DescriptionMaxLength} caracteres."));
        }

        if (remark.Length > NoteMaxLength)
        {
            errors.Add(new ValidationError(nameof(JournalEntry.Note), $"A observação aceita até {NoteMaxLength} caracteres."));
        }

        if (errors.Count > 0)
        {
            return SaveResult.Failure(errors);
        }

        if ((debitAccount, creditAccount, text, remark) == (entry.DebitAccount, entry.CreditAccount, entry.Description, entry.Note))
        {
            return SaveResult.Success();
        }

        entry.DebitAccount = debitAccount;
        entry.CreditAccount = creditAccount;
        entry.Description = text;
        entry.Note = remark;
        entry.IsSuggested = false;
        await journal.UpdateAsync(entry);

        return SaveResult.Success();
    }

    public async Task<SaveResult> RestoreAsync(Company company, Period period, int journalEntryId)
    {
        var entry = await journal.FindAsync(journalEntryId);

        if (entry is null)
        {
            return Refuse(string.Empty, MissingJournalMessage);
        }

        if (entry.IsSuggested)
        {
            return SaveResult.Success();
        }

        if (entry.IsReviewed)
        {
            return Refuse(string.Empty, "Este lançamento está confirmado. Desfaça a confirmação antes.");
        }

        var tables = await LoadTablesAsync(company);
        var source = entry.StatementEntryId is { } id ? await FindStatementAsync(period, id) : null;
        var allInvoices = (await ListCandidatesAsync(period)).Invoices;

        await journal.RemoveRangeAsync([entry.Id]);

        if (source is not null && source.Classification != StatementClassification.None)
        {
            var invoice = allInvoices.FirstOrDefault(candidate => candidate.Id == source.InvoiceId);
            await journal.AddRangeAsync([BuildEntry(period, tables, source, invoice)]);
        }

        return SaveResult.Success();
    }

    public async Task<ReconciliationSummary> RunAsync(Company company, Period period)
    {
        var started = history.Start();
        var tables = await LoadTablesAsync(company);
        var entries = (await statements.ListAsync(period.Id)).OrderBy(entry => entry.Date).ThenBy(entry => entry.Id).ToList();
        var (allInvoices, matchedElsewhere) = await ListCandidatesAsync(period);
        var receivables = allInvoices.Where(invoice => invoice.Direction == InvoiceDirection.Outgoing).ToList();
        var payables = allInvoices.Where(invoice => invoice.Direction == InvoiceDirection.Incoming).ToList();
        var usedInvoices = entries
            .Where(entry => entry.Classification == StatementClassification.Manual && entry.InvoiceId is not null)
            .Select(entry => entry.InvoiceId!.Value)
            .Concat(matchedElsewhere)
            .ToHashSet();
        var rules = tables.Rules
            .Select((rule, index) => (Rule: rule, Index: index, Keyword: TextNormalizer.Words(rule.Keyword)))
            .OrderByDescending(item => item.Keyword.Length)
            .ThenBy(item => item.Index)
            .ToList();

        foreach (var entry in entries.Where(entry => entry.Classification != StatementClassification.Manual))
        {
            Classify(entry, tables, receivables, payables, usedInvoices, rules);
        }

        await statementRepository.UpdateRangeAsync(entries);

        var kept = await RebuildJournalAsync(period, tables, entries, allInvoices);
        await RebuildIssuesAsync(period, entries);

        var summary = new ReconciliationSummary(
            entries.Count,
            entries.Count(entry => entry.Classification == StatementClassification.CustomerReceipt),
            entries.Count(entry => entry.Classification == StatementClassification.SupplierPayment),
            entries.Count(entry => entry.Classification == StatementClassification.Rule),
            entries.Count(entry => entry.Classification == StatementClassification.None),
            entries.Count(entry => entry.Classification != StatementClassification.None),
            kept);
        await history.RecordAsync(
            period.Id,
            RunKind.Reconciliation,
            $"Conciliação: {entries.Count} movimento(s), {summary.CustomerReceipts} recebimento(s), {summary.SupplierPayments} pagamento(s), {entries.Count(entry => entry.Classification == StatementClassification.None)} sem classificação",
            isSuccess: true,
            started);

        return summary;
    }

    private async Task<(IReadOnlyList<Invoice> Invoices, HashSet<int> MatchedElsewhere)> ListCandidatesAsync(Period period)
    {
        var candidates = (await invoices.ListAsync(period.Id)).ToList();
        var matched = new HashSet<int>();

        for (var offset = -InvoiceWindowMonths; offset <= InvoiceWindowMonths; offset++)
        {
            if (offset == 0 || await periods.FindAsync(period.CompanyId, period.YearMonth.AddMonths(offset)) is not { } other)
            {
                continue;
            }

            matched.UnionWith((await statements.ListAsync(other.Id)).Where(entry => entry.InvoiceId is not null).Select(entry => entry.InvoiceId!.Value));

            if (offset < 0)
            {
                candidates.AddRange(await invoices.ListAsync(other.Id));
            }
        }

        return (candidates, matched);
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
        var keptSources = existing
            .Where(item => (item.IsReviewed || !item.IsSuggested) && item.StatementEntryId is not null)
            .Select(item => item.StatementEntryId!.Value)
            .ToHashSet();

        await journal.RemoveSuggestedAsync(period.Id);

        var created = entries
            .Where(entry => entry.Classification != StatementClassification.None && !keptSources.Contains(entry.Id))
            .Select(entry => BuildEntry(period, tables, entry, allInvoices.FirstOrDefault(candidate => candidate.Id == entry.InvoiceId)))
            .ToList();

        await journal.AddRangeAsync(created);

        return keptSources.Count;
    }

    private static JournalEntry BuildEntry(Period period, AccountingTables tables, StatementEntry entry, Invoice? invoice)
    {
        var isCredit = entry.Kind == StatementEntryKind.Credit;

        return new JournalEntry
        {
            PeriodId = period.Id,
            Date = entry.Date,
            DebitAccount = isCredit ? tables.BankAccount : entry.AccountCode,
            CreditAccount = isCredit ? entry.AccountCode : tables.BankAccount,
            Amount = entry.Amount,
            Description = Describe(entry, invoice),
            StatementEntryId = entry.Id,
            IsSuggested = true
        };
    }

    private async Task<AccountingTables> LoadTablesAsync(Company company)
    {
        var tables = await tablesProvider.LoadAsync();
        var own = company.BankAccountCode;

        if (own.Length == 0)
        {
            return tables;
        }

        return tables.Accounts.Any(account => account.IsActive && account.Code == own)
            ? tables with { BankAccount = own }
            : throw new AccountingTablesException($"A conta do banco desta empresa ({own}) não existe ou está inativa. Escolha outra no cadastro da empresa.");
    }

    private async Task<StatementEntry?> FindStatementAsync(Period period, int statementEntryId) =>
        (await statements.ListAsync(period.Id)).FirstOrDefault(entry => entry.Id == statementEntryId);

    private async Task<bool> IsConfirmedAsync(Period period, int statementEntryId) =>
        (await journal.ListAsync(period.Id)).Any(entry => entry.IsReviewed && entry.StatementEntryId == statementEntryId);

    private async Task RemoveJournalAsync(Period period, int statementEntryId) =>
        await journal.RemoveRangeAsync((await journal.ListAsync(period.Id))
            .Where(entry => entry.StatementEntryId == statementEntryId && !entry.IsReviewed)
            .Select(entry => entry.Id)
            .ToList());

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
        var existing = await issues.ListAsync(period.Id);

        foreach (var entry in entries.Where(entry => entry.Classification == StatementClassification.None))
        {
            await AddUnclassifiedIssueAsync(period, entry, existing);
        }

        foreach (var entry in entries.Where(entry => entry.Classification != StatementClassification.None))
        {
            await RemoveUnclassifiedIssuesAsync(period, entry);
        }
    }

    private async Task AddUnclassifiedIssueAsync(Period period, StatementEntry entry, IReadOnlyList<Issue> existing)
    {
        var description = DescribeUnclassified(entry);

        if (existing.Any(issue => IsUnclassifiedIssue(issue, entry)))
        {
            return;
        }

        await issues.AddAsync(new Issue
        {
            PeriodId = period.Id,
            Area = IssueArea.Accounting,
            Severity = IssueSeverity.Medium,
            Code = StatementIssueCodes.Unclassified,
            Description = description,
            DocumentId = entry.DocumentId,
            StatementEntryId = entry.Id,
            CreatedAt = timeProvider.GetLocalNow().DateTime
        });
    }

    private async Task RemoveUnclassifiedIssuesAsync(Period period, StatementEntry entry) =>
        await issues.RemoveRangeAsync((await issues.ListAsync(period.Id))
            .Where(issue => IsUnclassifiedIssue(issue, entry) && issue.IsUntouched)
            .Select(issue => issue.Id)
            .ToList());

    private static bool IsUnclassifiedIssue(Issue issue, StatementEntry entry) =>
        issue.Code == StatementIssueCodes.Unclassified
        && (issue.StatementEntryId == entry.Id || (issue.StatementEntryId is null && issue.Description == DescribeUnclassified(entry)));

    private static string DescribeUnclassified(StatementEntry entry) =>
        $"{UnclassifiedLabel}: {entry.Date:dd/MM/yyyy} · {entry.Description} · R$ {entry.Amount.ToString("N2", PtBr)} ({(entry.Kind == StatementEntryKind.Credit ? "crédito" : "débito")}).";

    private static SaveResult Refuse(string field, string message) => SaveResult.Failure([new ValidationError(field, message)]);
}
