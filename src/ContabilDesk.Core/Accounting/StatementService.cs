using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Periods;

namespace ContabilDesk.Core.Accounting;

public sealed class StatementService(
    IStatementRepository statements,
    IJournalRepository journal,
    IIssueRepository issues,
    IDocumentRepository documents,
    IDocumentStorage storage,
    TimeProvider timeProvider) : IDocumentProcessor
{
    private const int MaxMessageLength = 300;

    public bool CanProcess(DocumentKind kind) => kind is DocumentKind.Ofx or DocumentKind.PdfStatement;

    public async Task<IReadOnlyList<StatementEntry>> ListAsync(int periodId)
    {
        var all = await statements.ListAsync(periodId);
        var active = (await documents.ListAsync(periodId, trashedOnly: false)).Select(document => document.Id).ToHashSet();

        return all.Where(entry => active.Contains(entry.DocumentId)).ToList();
    }

    public async Task ProcessAsync(Company company, Period period, Document document)
    {
        var source = document.Kind == DocumentKind.Ofx ? StatementSource.Ofx : StatementSource.Pdf;
        StatementReadResult read;

        await using (var stream = await storage.OpenReadAsync(document.StoredPath))
        {
            read = source == StatementSource.Ofx ? OfxReader.Read(stream) : PdfStatementReader.Read(stream, period.YearMonth.Year);
        }

        if (!read.IsRead)
        {
            await FailAsync(document, read.Error);
            return;
        }

        var existing = await statements.ListAsync(period.Id);
        var known = existing.Where(entry => entry.ExternalId.Length > 0).Select(entry => (entry.ExternalId, entry.Date, entry.Amount, entry.Kind)).ToHashSet();
        var created = new List<StatementEntry>();
        var skipped = 0;

        foreach (var parsed in read.Entries)
        {
            if (parsed.ExternalId.Length > 0 && !known.Add((parsed.ExternalId, parsed.Date, parsed.Amount, parsed.Kind)))
            {
                skipped++;
                continue;
            }

            created.Add(new StatementEntry
            {
                DocumentId = document.Id,
                PeriodId = period.Id,
                Date = parsed.Date,
                Description = Truncate(parsed.Description, 300),
                Amount = parsed.Amount,
                Kind = parsed.Kind,
                ExternalId = parsed.ExternalId,
                Source = source,
                IsUncertain = parsed.IsUncertain,
                Classification = StatementClassification.None
            });
        }

        await statements.AddRangeAsync(created);
        await RaiseIssuesAsync(period, document, source, created);

        var credits = created.Count(entry => entry.Kind == StatementEntryKind.Credit);
        var summary = $"{created.Count} movimento(s): {credits} crédito(s), {created.Count - credits} débito(s)";

        var uncertain = created.Any(entry => entry.IsUncertain);

        document.Status = DocumentStatus.Validated;
        document.NeedsConference = source == StatementSource.Pdf && uncertain;
        document.Message = Truncate(source == StatementSource.Pdf ? $"{(uncertain ? "PDF, conferir" : "PDF lido, sem movimentos incertos")}. {summary}" : summary + (skipped > 0 ? $"; {skipped} já existente(s)" : string.Empty), MaxMessageLength);
        await documents.UpdateAsync(document);
    }

    public async Task<string?> CheckMoveAsync(Document document)
    {
        var own = (await statements.ListAsync(document.PeriodId)).Where(entry => entry.DocumentId == document.Id).ToList();
        var entryIds = own.Select(entry => entry.Id).ToHashSet();
        var linked = (await journal.ListAsync(document.PeriodId)).Where(entry => entry.StatementEntryId is { } id && entryIds.Contains(id)).ToList();
        var confirmed = linked.Count(entry => entry.IsReviewed);

        if (confirmed > 0)
        {
            return $"Há {confirmed} lançamento(s) confirmado(s) ligado(s) a este extrato. Desfaça a confirmação na tela Lançamentos antes de mover o arquivo.";
        }

        var adjusted = linked.Count(entry => !entry.IsSuggested);

        if (adjusted > 0)
        {
            return $"Há {adjusted} lançamento(s) ajustado(s) à mão ligado(s) a este extrato. Desfaça o ajuste na tela Lançamentos antes de mover o arquivo.";
        }

        var manual = own.Count(entry => entry.Classification == StatementClassification.Manual);

        return manual == 0
            ? null
            : $"Há {manual} movimento(s) deste extrato classificado(s) à mão. Desfaça na tela Extrato bancário antes de mover o arquivo.";
    }

    public async Task MoveAsync(Company company, Period source, Period target, Document document)
    {
        var own = (await statements.ListAsync(source.Id)).Where(entry => entry.DocumentId == document.Id).ToList();
        var ownIds = own.Select(entry => entry.Id).ToHashSet();
        var linked = (await journal.ListAsync(source.Id)).Where(entry => entry.StatementEntryId is { } id && ownIds.Contains(id)).Select(entry => entry.Id).ToList();

        await journal.RemoveRangeAsync(linked);
        await issues.RemoveOpenByDocumentAsync(document.Id);

        var known = (await statements.ListAsync(target.Id)).Where(entry => entry.ExternalId.Length > 0).Select(entry => (entry.ExternalId, entry.Date, entry.Amount, entry.Kind)).ToHashSet();
        var kept = new List<StatementEntry>();
        var duplicated = new List<int>();

        foreach (var entry in own)
        {
            if (entry.ExternalId.Length > 0 && !known.Add((entry.ExternalId, entry.Date, entry.Amount, entry.Kind)))
            {
                duplicated.Add(entry.Id);
                continue;
            }

            entry.PeriodId = target.Id;
            entry.Classification = StatementClassification.None;
            entry.Category = string.Empty;
            entry.AccountCode = string.Empty;
            entry.InvoiceId = null;
            kept.Add(entry);
        }

        await statements.RemoveRangeAsync(duplicated);
        await statements.UpdateRangeAsync(kept);

        var origin = document.Kind == DocumentKind.Ofx ? StatementSource.Ofx : StatementSource.Pdf;
        await RaiseIssuesAsync(target, document, origin, kept);

        if (duplicated.Count > 0)
        {
            document.Message = Truncate($"{document.Message}; {duplicated.Count} já existente(s) na nova competência", MaxMessageLength);
            await documents.UpdateAsync(document);
        }
    }

    private async Task RaiseIssuesAsync(Period period, Document document, StatementSource source, List<StatementEntry> created)
    {
        var now = timeProvider.GetLocalNow().DateTime;

        if (source == StatementSource.Pdf)
        {
            await AddIssueAsync(period, document, StatementIssueCodes.PdfStatement, IssueSeverity.Medium, $"Extrato em PDF ({document.OriginalName}) lido por heurística: PDF, conferir os {created.Count} movimento(s).", now);

            var uncertain = created.Count(entry => entry.IsUncertain);

            if (uncertain > 0)
            {
                await AddIssueAsync(period, document, StatementIssueCodes.UncertainSign, IssueSeverity.Medium, $"Extrato em PDF ({document.OriginalName}): {uncertain} movimento(s) com sinal incerto (crédito ou débito deduzido pelo histórico).", now);
            }
        }

        var outside = created.Count(entry => new YearMonth(entry.Date.Year, entry.Date.Month) != period.YearMonth);

        if (outside > 0)
        {
            await AddIssueAsync(period, document, StatementIssueCodes.OutsidePeriod, IssueSeverity.Low, $"Extrato ({document.OriginalName}): {outside} movimento(s) com data fora da competência {period.YearMonth.Month:00}/{period.YearMonth.Year}.", now);
        }
    }

    private async Task AddIssueAsync(Period period, Document document, string code, IssueSeverity severity, string description, DateTime now)
    {
        var existing = await issues.ListAsync(period.Id);

        if (existing.Any(issue => issue.Code == code && issue.Description == description))
        {
            return;
        }

        await issues.AddAsync(new Issue
        {
            PeriodId = period.Id,
            Area = IssueArea.Accounting,
            Severity = severity,
            Code = code,
            Description = description,
            DocumentId = document.Id,
            CreatedAt = now
        });
    }

    private async Task FailAsync(Document document, string message)
    {
        document.Status = DocumentStatus.Failed;
        document.Message = Truncate(message, MaxMessageLength);
        await documents.UpdateAsync(document);
    }

    private static string Truncate(string text, int length) => text.Length > length ? text[..(length - 1)] + "…" : text;
}
