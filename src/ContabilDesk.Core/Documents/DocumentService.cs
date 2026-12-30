using System.Security.Cryptography;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.History;
using ContabilDesk.Core.Invoices;

namespace ContabilDesk.Core.Documents;

public sealed class DocumentService(
    IDocumentRepository repository,
    IDocumentStorage storage,
    IEnumerable<IDocumentProcessor> processors,
    HistoryService history,
    TimeProvider timeProvider)
{
    public const long MaxFileSize = 50L * 1024 * 1024;

    public Task<IReadOnlyList<Document>> ListAsync(int periodId, bool trashedOnly) => repository.ListAsync(periodId, trashedOnly);

    public async Task<IReadOnlyList<DocumentImportResult>> ImportAsync(Company company, Period period, IReadOnlyList<string> paths)
    {
        var results = new List<DocumentImportResult>();
        var started = history.Start();

        try
        {
            foreach (var path in paths)
            {
                results.Add(await ImportAsync(company, period, path));
            }
        }
        catch
        {
            await history.RecordAsync(period.Id, RunKind.Import, $"Envio interrompido por erro depois de {results.Count} de {paths.Count} arquivo(s).", isSuccess: false, started);
            throw;
        }

        if (results.Count > 0)
        {
            var added = results.Count(result => result.Outcome == DocumentImportOutcome.Added);
            var attention = results.Count(result => result.NeedsAttention);
            var names = string.Join(", ", results.Select(result => result.FileName));

            await history.RecordAsync(period.Id, RunKind.Import, $"{added} arquivo(s) guardado(s), {attention} com atenção: {names}", isSuccess: true, started);
        }

        return results;
    }

    public async Task TrashAsync(int id)
    {
        var document = await repository.FindAsync(id);

        if (document is null || document.Status == DocumentStatus.Trashed)
        {
            return;
        }

        document.PreviousStatus = document.Status;
        document.Status = DocumentStatus.Trashed;
        await repository.UpdateAsync(document);
        await history.RecordAsync(document.PeriodId, RunKind.Trash, $"{document.OriginalName} movido para a lixeira");
    }

    public async Task RestoreAsync(int id)
    {
        var document = await repository.FindAsync(id);

        if (document is null || document.Status != DocumentStatus.Trashed)
        {
            return;
        }

        document.Status = document.PreviousStatus ?? DocumentStatus.Received;
        document.PreviousStatus = null;
        await repository.UpdateAsync(document);
        await history.RecordAsync(document.PeriodId, RunKind.Restore, $"{document.OriginalName} restaurado da lixeira");
    }

    public async Task<DocumentMoveResult> MoveAsync(Company company, Period source, Period target, int id)
    {
        var document = await repository.FindAsync(id);

        if (document is null || document.PeriodId != source.Id)
        {
            return new DocumentMoveResult(false, "O arquivo não foi encontrado nesta competência.");
        }

        if (document.Status == DocumentStatus.Trashed)
        {
            return new DocumentMoveResult(false, "O arquivo está na lixeira. Restaure o arquivo antes de movê-lo.");
        }

        if (source.Id == target.Id)
        {
            return new DocumentMoveResult(false, "O arquivo já está nessa competência.");
        }

        var duplicate = await repository.FindAsync(target.Id, document.Sha256Hash);

        if (duplicate is not null)
        {
            return new DocumentMoveResult(false, duplicate.Status == DocumentStatus.Trashed
                ? "Este arquivo já está na lixeira da competência de destino. Restaure-o lá em vez de movê-lo."
                : "Este arquivo já existe na competência de destino.");
        }

        var processor = document.Status == DocumentStatus.Failed ? null : processors.FirstOrDefault(candidate => candidate.CanProcess(document.Kind));
        var blocked = processor is null ? null : await processor.CheckMoveAsync(document);

        if (blocked is not null)
        {
            return new DocumentMoveResult(false, blocked);
        }

        var previousPath = document.StoredPath;
        document.StoredPath = await storage.MoveAsync(previousPath, company.Cnpj, target.YearMonth, document.Sha256Hash, document.OriginalName);
        document.PeriodId = target.Id;

        try
        {
            await repository.UpdateAsync(document);
        }
        catch
        {
            await storage.MoveAsync(document.StoredPath, company.Cnpj, source.YearMonth, document.Sha256Hash, document.OriginalName);
            throw;
        }

        if (processor is not null)
        {
            await processor.MoveAsync(company, source, target, document);
        }

        var message = $"{document.OriginalName} agora está em {target.YearMonth.Month:00}/{target.YearMonth.Year}.";
        await history.RecordAsync(source.Id, RunKind.Move, message);
        await history.RecordAsync(target.Id, RunKind.Move, $"{document.OriginalName} veio de {source.YearMonth.Month:00}/{source.YearMonth.Year}.");

        return new DocumentMoveResult(true, message);
    }

    private async Task<DocumentImportResult> ImportAsync(Company company, Period period, string path)
    {
        var fileName = Path.GetFileName(path);

        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);

            if (stream.Length > MaxFileSize)
            {
                return Rejected(fileName, "Arquivo maior que 50 MB.");
            }

            var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream));
            var duplicate = await repository.FindAsync(period.Id, hash);

            if (duplicate is not null)
            {
                return new DocumentImportResult(fileName, DocumentImportOutcome.Duplicate, duplicate, DuplicateMessage(duplicate));
            }

            var detection = DocumentKindDetector.Detect(fileName, stream);
            var storedPath = await storage.StoreAsync(path, company.Cnpj, period.YearMonth, hash, fileName);

            var document = new Document
            {
                PeriodId = period.Id,
                OriginalName = fileName,
                StoredPath = storedPath,
                Sha256Hash = hash,
                Kind = detection.Kind,
                Size = stream.Length,
                UploadedAt = timeProvider.GetLocalNow().DateTime,
                Status = detection.IsRecognized ? DocumentStatus.Received : DocumentStatus.Failed,
                Message = detection.Message,
                NeedsConference = detection.Kind is DocumentKind.Pdf or DocumentKind.PdfStatement or DocumentKind.PaySlip
            };

            await repository.AddAsync(document);

            if (document.Status == DocumentStatus.Received)
            {
                var processor = processors.FirstOrDefault(candidate => candidate.CanProcess(document.Kind));

                if (processor is not null)
                {
                    await processor.ProcessAsync(company, period, document);
                }
            }

            return new DocumentImportResult(fileName, DocumentImportOutcome.Added, document, document.Message);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Rejected(fileName, "Não foi possível ler o arquivo (em uso, sem permissão ou removido).");
        }
    }

    private static DocumentImportResult Rejected(string fileName, string message) =>
        new(fileName, DocumentImportOutcome.Rejected, null, message);

    private static string DuplicateMessage(Document existing) => existing.Status == DocumentStatus.Trashed
        ? "Já existe na lixeira desta competência. Restaure o arquivo em vez de enviar de novo."
        : "Este arquivo já foi enviado nesta competência.";
}
