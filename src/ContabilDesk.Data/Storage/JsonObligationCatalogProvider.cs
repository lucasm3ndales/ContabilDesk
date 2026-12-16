using System.Text.Json;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Obligations;

namespace ContabilDesk.Data.Storage;

public sealed class JsonObligationCatalogProvider(string userFolder, string bundledFolder) : IObligationCatalogProvider
{
    public const string FileName = "obligations.json";
    public const long MaxImportSize = 1024 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public async Task<ObligationCatalog> LoadAsync()
    {
        foreach (var folder in new[] { userFolder, bundledFolder })
        {
            var path = Path.Combine(folder, FileName);

            if (File.Exists(path))
            {
                return await ReadAsync(path);
            }
        }

        throw new ObligationCatalogException($"Arquivo da lista de obrigações não encontrado: {FileName}.");
    }

    public async Task<ObligationCatalog> ImportAsync(string path)
    {
        await ReadAsync(path);
        Directory.CreateDirectory(userFolder);

        var target = Path.Combine(userFolder, FileName);
        var temporary = target + ".tmp";
        File.Copy(path, temporary, overwrite: true);
        File.Move(temporary, target, overwrite: true);

        return await LoadAsync();
    }

    private static async Task<ObligationCatalog> ReadAsync(string path)
    {
        var fileName = Path.GetFileName(path);
        CatalogFile? file;

        try
        {
            await using var stream = File.OpenRead(path);

            if (stream.Length > MaxImportSize)
            {
                throw new ObligationCatalogException($"{fileName}: arquivo grande demais (mais de 1 MB).");
            }

            file = await JsonSerializer.DeserializeAsync<CatalogFile>(stream, Options);
        }
        catch (JsonException exception)
        {
            throw new ObligationCatalogException($"{fileName}: arquivo inválido ({exception.Message}).");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ObligationCatalogException($"{fileName}: não foi possível ler o arquivo.");
        }

        if (file?.Obligations is not { Count: > 0 })
        {
            throw new ObligationCatalogException($"{fileName}: não encontrei nenhuma obrigação no arquivo.");
        }

        var definitions = file.Obligations.Select(item => Parse(item, fileName)).ToList();

        if (definitions.Select(definition => definition.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count() != definitions.Count)
        {
            throw new ObligationCatalogException($"{fileName}: há códigos repetidos.");
        }

        return new ObligationCatalog(definitions, file.Example);
    }

    private static ObligationDefinition Parse(ObligationFile? item, string fileName)
    {
        var code = item?.Code?.Trim() ?? string.Empty;
        var name = item?.Name?.Trim() ?? string.Empty;

        if (code.Length is 0 or > ObligationLimits.CodeMaxLength || name.Length is 0 or > ObligationLimits.NameMaxLength)
        {
            throw new ObligationCatalogException($"{fileName}: cada obrigação precisa de code (até {ObligationLimits.CodeMaxLength} caracteres) e name (até {ObligationLimits.NameMaxLength}).");
        }

        var label = $"{fileName}, {code}";
        var regimes = (item!.Regimes ?? []).Select(regime => Value<TaxRegime>(regime, label, "regimes")).Distinct().ToList();

        if (regimes.Count == 0)
        {
            throw new ObligationCatalogException($"{label}: informe ao menos um regime.");
        }

        if (item.AnnualMonth is < 1 or > 12)
        {
            throw new ObligationCatalogException($"{label}: annualMonth precisa estar entre 1 e 12.");
        }

        return new ObligationDefinition(code, name, Value<IssueArea>(item.Area, label, "area"), regimes, item.AnnualMonth);
    }

    private static TValue Value<TValue>(string? text, string label, string field)
        where TValue : struct, Enum
    {
        var known = Enum.GetNames<TValue>().FirstOrDefault(name => string.Equals(name, text?.Trim(), StringComparison.OrdinalIgnoreCase));

        return known is null
            ? throw new ObligationCatalogException($"{label}: valor inválido em {field}. Use {string.Join(", ", Enum.GetNames<TValue>())}.")
            : Enum.Parse<TValue>(known);
    }

    private sealed class CatalogFile
    {
        public bool Example { get; set; }

        public List<ObligationFile>? Obligations { get; set; }
    }

    private sealed class ObligationFile
    {
        public string? Code { get; set; }

        public string? Name { get; set; }

        public string? Area { get; set; }

        public List<string>? Regimes { get; set; }

        public int? AnnualMonth { get; set; }
    }
}
