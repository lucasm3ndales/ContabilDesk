using System.Security.Cryptography;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.History;
using ContabilDesk.Core.Search;

namespace ContabilDesk.Core.Obligations;

public sealed class ObligationService(
    IObligationCatalogProvider catalog,
    IObligationRepository deliveries,
    IDocumentStorage storage,
    HistoryService history,
    TimeProvider timeProvider)
{
    public const int NoteMaxLength = 500;
    public const int ReceiptNameMaxLength = 260;

    private const string MissingMessage = "Esta obrigação não está mais na lista. Atualize a tela.";

    public async Task<ObligationChecklist> ListAsync(Company company, Period period)
    {
        var loaded = await catalog.LoadAsync();
        var saved = (await deliveries.ListAsync(period.Id)).ToDictionary(delivery => delivery.Code, StringComparer.OrdinalIgnoreCase);
        var items = new List<ObligationDelivery>();

        foreach (var definition in loaded.Definitions.Where(definition => definition.Applies(company.TaxRegime, period.YearMonth.Month)))
        {
            var delivery = saved.Remove(definition.Code, out var found)
                ? found
                : new ObligationDelivery { PeriodId = period.Id, Code = definition.Code };
            delivery.Name = definition.Name;
            delivery.Area = definition.Area;
            items.Add(delivery);
        }

        items.AddRange(saved.Values.Where(delivery => delivery.Status != ObligationStatus.Pending || delivery.Note.Length > 0 || delivery.ReceiptPath.Length > 0));

        return new ObligationChecklist(
            items.OrderBy(item => item.Area).ThenBy(item => item.Name, TextSearch.CreateOrder()).ToList(),
            loaded.IsExample);
    }

    public Task<ObligationCatalog> ImportCatalogAsync(string path) => catalog.ImportAsync(path);

    public async Task<SaveResult> SaveAsync(Company company, Period period, string code, ObligationChange change)
    {
        var delivery = (await ListAsync(company, period)).Items.FirstOrDefault(item => item.Code == code);

        if (delivery is null)
        {
            return SaveResult.Failure([new ValidationError(string.Empty, MissingMessage)]);
        }

        var note = change.Note.Trim();
        var errors = new List<ValidationError>();
        var date = change.DeliveredAt?.Date;

        if (change.Status == ObligationStatus.Delivered && date is null)
        {
            errors.Add(new ValidationError(nameof(ObligationDelivery.DeliveredAt), "Informe a data da entrega."));
        }
        else if (change.Status == ObligationStatus.Delivered && date > timeProvider.GetLocalNow().Date)
        {
            errors.Add(new ValidationError(nameof(ObligationDelivery.DeliveredAt), "A data da entrega não pode ser futura."));
        }

        if (note.Length > NoteMaxLength)
        {
            errors.Add(new ValidationError(nameof(ObligationDelivery.Note), $"A observação aceita até {NoteMaxLength} caracteres."));
        }

        var receiptError = change.ReceiptSource is null ? null : CheckReceipt(change.ReceiptSource);

        if (receiptError is not null)
        {
            errors.Add(new ValidationError(nameof(ObligationDelivery.ReceiptName), receiptError));
        }

        if (errors.Count > 0)
        {
            return SaveResult.Failure(errors);
        }

        if (change.ReceiptSource is { } source)
        {
            string hash;

            await using (var stream = File.OpenRead(source))
            {
                hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream));
            }

            var name = Path.GetFileName(source);
            delivery.ReceiptPath = await storage.StoreAsync(source, company.Cnpj, period.YearMonth, hash, name);
            delivery.ReceiptName = name.Length > ReceiptNameMaxLength ? name[..ReceiptNameMaxLength] : name;
        }
        else if (change.RemovesReceipt)
        {
            delivery.ReceiptPath = string.Empty;
            delivery.ReceiptName = string.Empty;
        }

        delivery.Status = change.Status;
        delivery.DeliveredAt = change.Status == ObligationStatus.Delivered ? date : null;
        delivery.Note = note;
        await deliveries.SaveAsync(delivery);
        await history.RecordAsync(period.Id, RunKind.Obligation, $"{delivery.Name}: {Describe(delivery.Status)}");

        return SaveResult.Success();
    }

    public async Task<SaveResult> ToggleAsync(Company company, Period period, string code)
    {
        var delivery = (await ListAsync(company, period)).Items.FirstOrDefault(item => item.Code == code);

        if (delivery is null)
        {
            return SaveResult.Failure([new ValidationError(string.Empty, MissingMessage)]);
        }

        var isDelivered = delivery.Status == ObligationStatus.Delivered;

        return await SaveAsync(company, period, code, new ObligationChange(
            isDelivered ? ObligationStatus.Pending : ObligationStatus.Delivered,
            isDelivered ? null : timeProvider.GetLocalNow().Date,
            delivery.Note));
    }

    public string LocateReceipt(ObligationDelivery delivery) => storage.Locate(delivery.ReceiptPath);

    public static string Describe(ObligationStatus status) => status switch
    {
        ObligationStatus.Delivered => "entregue",
        ObligationStatus.NotApplicable => "não se aplica",
        _ => "pendente"
    };

    private static string? CheckReceipt(string path)
    {
        var file = new FileInfo(path);

        if (!file.Exists)
        {
            return "Arquivo não encontrado.";
        }

        return file.Length > DocumentService.MaxFileSize ? "Arquivo maior que 50 MB." : null;
    }
}
