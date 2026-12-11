using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Validation;

namespace ContabilDesk.Core.Invoices;

public sealed class InvoiceService(
    IInvoiceRepository invoices,
    IIssueRepository issues,
    IDocumentRepository documents,
    IDocumentStorage storage,
    TimeProvider timeProvider) : IDocumentProcessor
{
    private const int MaxGapNumbersListed = 20;

    public static bool IsReadable(DocumentKind kind) => kind is DocumentKind.NFe or DocumentKind.NFCe or DocumentKind.NFSe;

    public bool CanProcess(DocumentKind kind) => IsReadable(kind);

    public async Task<IReadOnlyList<Invoice>> ListAsync(int periodId)
    {
        var all = await invoices.ListAsync(periodId);
        var active = (await documents.ListAsync(periodId, trashedOnly: false)).Select(document => document.Id).ToHashSet();

        return all.Where(invoice => active.Contains(invoice.DocumentId)).ToList();
    }

    public Task<IReadOnlyList<Issue>> ListIssuesAsync(int periodId) => issues.ListAsync(periodId);

    public async Task ProcessAsync(Company company, Period period, Document document)
    {
        InvoiceReadResult read;

        await using (var stream = await storage.OpenReadAsync(document.StoredPath))
        {
            read = InvoiceReader.Read(stream, document.Kind);
        }

        if (!read.IsRead)
        {
            await FailAsync(document, read.Error);
            return;
        }

        var parsed = read.Invoice!;
        var direction = Classify(company.Cnpj, parsed);

        if (direction is null)
        {
            await FailAsync(document, $"A nota não é da empresa selecionada: o CNPJ {Cnpj.Format(company.Cnpj)} não aparece como emitente nem como destinatário.");
            return;
        }

        var existing = await invoices.FindAsync(company.Id, parsed.AccessKey);

        if (existing is not null)
        {
            await FailAsync(document, $"Esta nota (nº {existing.Number}, série {existing.Series}) já foi lida de outro arquivo.");
            return;
        }

        var invoice = Build(company, period, document, parsed, direction.Value);
        await invoices.AddAsync(invoice);

        var created = await CheckAsync(company, period, document, invoice);
        var summary = $"{(direction == InvoiceDirection.Incoming ? "Entrada" : "Saída")}, nº {invoice.Number}";

        document.Status = DocumentStatus.Validated;
        document.Message = created == 0 ? summary : $"{summary}. {created} pendência(s) fiscal(is) gerada(s).";
        await documents.UpdateAsync(document);
    }

    public Task<string?> CheckMoveAsync(Document document) => Task.FromResult<string?>(null);

    public async Task MoveAsync(Company company, Period source, Period target, Document document)
    {
        await invoices.MoveAsync(document.Id, target.Id);
        await issues.RemoveOpenByDocumentAsync(document.Id);

        var moved = (await ListAsync(target.Id)).FirstOrDefault(invoice => invoice.DocumentId == document.Id);

        if (moved is not null)
        {
            var created = await CheckAsync(company, target, document, moved);
            var summary = $"{(moved.Direction == InvoiceDirection.Incoming ? "Entrada" : "Saída")}, nº {moved.Number}";

            document.Message = created == 0 ? summary : $"{summary}. {created} pendência(s) fiscal(is) gerada(s).";
            await documents.UpdateAsync(document);
        }

        await RebuildNumberingAsync(company, source);
        await RebuildNumberingAsync(company, target);
    }

    private async Task RebuildNumberingAsync(Company company, Period period)
    {
        await issues.RemoveOpenAsync(period.Id, InvoiceIssueCodes.NumberingGap);

        var groups = (await ListAsync(period.Id))
            .Where(invoice => invoice.Direction == InvoiceDirection.Outgoing && invoice.IssuerCnpj == company.Cnpj)
            .GroupBy(invoice => (invoice.Kind, invoice.Series));

        foreach (var group in groups)
        {
            var representative = group.First();
            var document = await documents.FindAsync(representative.DocumentId);

            if (document is not null)
            {
                await CheckNumberingAsync(company, period, document, representative);
            }
        }
    }

    public static InvoiceDirection? Classify(string companyCnpj, ParsedInvoice invoice)
    {
        if (invoice.IssuerCnpj == companyCnpj)
        {
            return InvoiceDirection.Outgoing;
        }

        return invoice.RecipientCnpj == companyCnpj ? InvoiceDirection.Incoming : null;
    }

    private async Task FailAsync(Document document, string message)
    {
        document.Status = DocumentStatus.Failed;
        document.Message = message.Length > MaxMessageLength ? message[..(MaxMessageLength - 1)] + "…" : message;
        await documents.UpdateAsync(document);
    }

    private const int MaxMessageLength = 300;

    private static Invoice Build(Company company, Period period, Document document, ParsedInvoice parsed, InvoiceDirection direction) => new()
    {
        DocumentId = document.Id,
        CompanyId = company.Id,
        PeriodId = period.Id,
        Kind = parsed.Kind,
        AccessKey = parsed.AccessKey,
        Number = parsed.Number,
        Series = parsed.Series,
        IssuedAt = parsed.IssuedAt,
        IssuerCnpj = parsed.IssuerCnpj,
        IssuerName = parsed.IssuerName,
        RecipientCnpj = parsed.RecipientCnpj,
        RecipientName = parsed.RecipientName,
        TotalAmount = parsed.TotalAmount,
        Icms = parsed.Icms,
        Pis = parsed.Pis,
        Cofins = parsed.Cofins,
        Iss = parsed.Iss,
        Ibs = parsed.Ibs,
        Cbs = parsed.Cbs,
        IsIssRetained = parsed.IsIssRetained,
        Direction = direction,
        Items = parsed.Items.Select(item => new InvoiceItem
        {
            Order = item.Order,
            Description = item.Description,
            Quantity = item.Quantity,
            UnitPrice = item.UnitPrice,
            TotalAmount = item.TotalAmount,
            Ncm = item.Ncm,
            Cfop = item.Cfop
        }).ToList()
    };

    private async Task<int> CheckAsync(Company company, Period period, Document document, Invoice invoice)
    {
        var created = 0;
        var label = $"Nota nº {invoice.Number}";

        if (new YearMonth(invoice.IssuedAt.Year, invoice.IssuedAt.Month) != period.YearMonth)
        {
            created += await AddIssueAsync(period, document, InvoiceIssueCodes.OutsidePeriod, IssueSeverity.Medium,
                $"{label} emitida em {invoice.IssuedAt:dd/MM/yyyy}, fora da competência {period.YearMonth.Month:00}/{period.YearMonth.Year}.");
        }

        if (invoice is { Kind: DocumentKind.NFSe, Direction: InvoiceDirection.Incoming, IsIssRetained: true })
        {
            created += await AddIssueAsync(period, document, InvoiceIssueCodes.RetainedIss, IssueSeverity.Medium,
                $"{label}: serviço tomado com ISS retido. Conferir o recolhimento.");
        }

        if (invoice.Direction == InvoiceDirection.Outgoing)
        {
            created += await CheckNumberingAsync(company, period, document, invoice);
        }

        return created;
    }

    private async Task<int> CheckNumberingAsync(Company company, Period period, Document document, Invoice invoice)
    {
        var siblings = (await ListAsync(period.Id))
            .Where(other => other.Direction == InvoiceDirection.Outgoing && other.Kind == invoice.Kind && other.Series == invoice.Series && other.IssuerCnpj == company.Cnpj)
            .Select(other => long.TryParse(other.Number, out var number) ? number : (long?)null)
            .OfType<long>()
            .Distinct()
            .Order()
            .ToList();
        var created = 0;

        for (var index = 1; index < siblings.Count; index++)
        {
            var missingFrom = siblings[index - 1] + 1;
            var missingTo = siblings[index] - 1;

            if (missingTo < missingFrom || missingTo - missingFrom >= MaxGapNumbersListed)
            {
                continue;
            }

            var range = missingFrom == missingTo ? $"o número {missingFrom}" : $"os números {missingFrom} a {missingTo}";
            created += await AddIssueAsync(period, document, InvoiceIssueCodes.NumberingGap, IssueSeverity.Low,
                $"Quebra de numeração ({KindName(invoice.Kind)}, série {invoice.Series}): faltam {range}.");
        }

        return created;
    }

    private async Task<int> AddIssueAsync(Period period, Document document, string code, IssueSeverity severity, string description)
    {
        var existing = await issues.ListAsync(period.Id);

        if (existing.Any(issue => issue.Code == code && issue.Description == description))
        {
            return 0;
        }

        await issues.AddAsync(new Issue
        {
            PeriodId = period.Id,
            Area = IssueArea.Fiscal,
            Severity = severity,
            Code = code,
            Description = description,
            DocumentId = document.Id,
            CreatedAt = timeProvider.GetLocalNow().DateTime
        });

        return 1;
    }

    private static string KindName(DocumentKind kind) => kind switch
    {
        DocumentKind.NFe => "NF-e",
        DocumentKind.NFCe => "NFC-e",
        _ => "NFS-e"
    };
}
