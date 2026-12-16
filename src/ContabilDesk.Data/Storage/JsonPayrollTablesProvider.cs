using System.Text.Json;
using System.Text.Json.Serialization;
using ContabilDesk.Core.Payroll;
using ContabilDesk.Core.Periods;

namespace ContabilDesk.Data.Storage;

public sealed class JsonPayrollTablesProvider(string userFolder, string bundledFolder) : IPayrollTablesProvider
{
    public const string FileName = "payroll.json";
    public const long MaxImportSize = 1024 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public async Task<IReadOnlyList<PayrollTable>> LoadAsync()
    {
        var tables = new List<PayrollTable>();

        foreach (var folder in new[] { userFolder, bundledFolder })
        {
            var path = Path.Combine(folder, FileName);

            if (!File.Exists(path))
            {
                continue;
            }

            foreach (var table in Parse(await ReadAsync(path)))
            {
                if (tables.All(existing => existing.ValidityStart != table.ValidityStart))
                {
                    tables.Add(table);
                }
            }
        }

        return tables.Count > 0 ? tables : throw new PayrollTablesException($"Arquivo de tabelas da folha não encontrado: {FileName}.");
    }

    public async Task<IReadOnlyList<PayrollTable>> ImportAsync(string path)
    {
        var imported = await ReadAsync(path);
        var parsed = Parse(imported);
        var target = Path.Combine(userFolder, FileName);
        var merged = File.Exists(target) ? (await ReadAsync(target)).Tables ?? [] : [];
        var replaced = parsed.Select(table => table.ValidityStart).ToHashSet();

        merged.RemoveAll(table => YearMonth.TryParse(table.ValidityStart, out var start) && replaced.Contains(start));
        merged.AddRange(imported.Tables!);

        var file = new TablesFile { Tables = merged.OrderBy(table => table.ValidityStart, StringComparer.Ordinal).ToList() };
        Parse(file);

        Directory.CreateDirectory(userFolder);
        var temporary = target + ".tmp";

        await using (var stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, file, Options);
        }

        File.Move(temporary, target, overwrite: true);
        return await LoadAsync();
    }

    private static async Task<TablesFile> ReadAsync(string path)
    {
        var fileName = Path.GetFileName(path);

        try
        {
            await using var stream = File.OpenRead(path);

            if (stream.Length > MaxImportSize)
            {
                throw new PayrollTablesException($"{fileName}: arquivo grande demais (mais de 1 MB).");
            }

            return await JsonSerializer.DeserializeAsync<TablesFile>(stream, Options) ?? new TablesFile();
        }
        catch (JsonException exception)
        {
            throw new PayrollTablesException($"{fileName}: arquivo inválido ({exception.Message}).");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new PayrollTablesException($"{fileName}: não foi possível ler o arquivo.");
        }
    }

    private static IReadOnlyList<PayrollTable> Parse(TablesFile file)
    {
        if (file.Tables is not { Count: > 0 })
        {
            throw new PayrollTablesException("Não encontrei nenhuma tabela da folha no arquivo.");
        }

        var tables = file.Tables.Select(Parse).ToList();
        var ordered = tables.OrderBy(table => table.ValidityStart).ToList();

        if (ordered.Zip(ordered.Skip(1)).Any(pair => pair.First.ValidityEnd.CompareTo(pair.Second.ValidityStart) >= 0))
        {
            throw new PayrollTablesException("Há tabelas da folha com vigências que se sobrepõem.");
        }

        return tables;
    }

    private static PayrollTable Parse(TableFile table)
    {
        if (!YearMonth.TryParse(table.ValidityStart, out var start) || !YearMonth.TryParse(table.ValidityEnd, out var end) || start.CompareTo(end) > 0)
        {
            throw new PayrollTablesException("Cada tabela precisa de validityStart e validityEnd no formato AAAA-MM, em ordem.");
        }

        var label = $"Tabela de {table.ValidityStart}";
        var inss = (table.Inss ?? []).Select(bracket => new InssBracket(
            Positive(bracket.Ceiling, label, "inss.ceiling"),
            Rate(bracket.Rate, label, "inss.rate"))).ToList();
        var irrf = (table.Irrf ?? []).Select(bracket => new IrrfBracket(
            bracket.Ceiling is null ? null : Positive(bracket.Ceiling, label, "irrf.ceiling"),
            Rate(bracket.Rate, label, "irrf.rate"),
            Amount(bracket.Deduction, label, "irrf.deduction"))).ToList();

        if (inss.Count == 0 || !IsAscending(inss.Select(bracket => bracket.Ceiling)))
        {
            throw new PayrollTablesException($"{label}: as faixas do INSS precisam existir e estar em ordem crescente.");
        }

        if (irrf.Count == 0 || irrf[^1].Ceiling is not null || irrf.SkipLast(1).Any(bracket => bracket.Ceiling is null)
            || !IsAscending(irrf.SkipLast(1).Select(bracket => bracket.Ceiling!.Value)))
        {
            throw new PayrollTablesException($"{label}: as faixas do IRRF precisam estar em ordem crescente e só a última fica sem ceiling.");
        }

        var reduction = table.Reduction ?? throw Missing(label, "reduction");

        return new PayrollTable(
            start,
            end,
            inss,
            irrf,
            Amount(table.DependentDeduction, label, "dependentDeduction"),
            Amount(table.SimplifiedDiscount, label, "simplifiedDiscount"),
            new IrrfReduction(
                Amount(reduction.FullIncomeLimit, label, "reduction.fullIncomeLimit"),
                Amount(reduction.FullAmount, label, "reduction.fullAmount"),
                Amount(reduction.PartialIncomeLimit, label, "reduction.partialIncomeLimit"),
                Amount(reduction.PartialConstant, label, "reduction.partialConstant"),
                Amount(reduction.PartialFactor, label, "reduction.partialFactor")),
            Amount(table.MinimumWithholding, label, "minimumWithholding"),
            Rate(table.FgtsRate, label, "fgtsRate"),
            Rate(table.TransportVoucherRate, label, "transportVoucherRate"),
            Positive(table.MonthlyHours, label, "monthlyHours"),
            Positive(table.MonthlyDays, label, "monthlyDays"),
            Positive(table.Overtime50Multiplier, label, "overtime50Multiplier"),
            Positive(table.Overtime100Multiplier, label, "overtime100Multiplier"),
            Rate(table.OvertimeAlertRate, label, "overtimeAlertRate"),
            table.Sources ?? []);
    }

    private static bool IsAscending(IEnumerable<decimal> values)
    {
        var list = values.ToList();

        return list.Zip(list.Skip(1)).All(pair => pair.First < pair.Second);
    }

    private static decimal Amount(decimal? value, string label, string field) =>
        value is { } amount && amount >= 0 ? amount : throw Missing(label, field);

    private static decimal Positive(decimal? value, string label, string field) =>
        value is { } amount && amount > 0 ? amount : throw Missing(label, field);

    private static decimal Rate(decimal? value, string label, string field) =>
        value is { } rate && rate is >= 0 and <= 1 ? rate : throw new PayrollTablesException($"{label}: informe {field} entre 0 e 1 (8% = 0.08).");

    private static PayrollTablesException Missing(string label, string field) =>
        new($"{label}: informe um valor válido em {field}.");

    private sealed class TablesFile
    {
        public List<TableFile>? Tables { get; set; }
    }

    private sealed class TableFile
    {
        public string? ValidityStart { get; set; }

        public string? ValidityEnd { get; set; }

        public List<string>? Sources { get; set; }

        public List<InssFile>? Inss { get; set; }

        public List<IrrfFile>? Irrf { get; set; }

        public decimal? DependentDeduction { get; set; }

        public decimal? SimplifiedDiscount { get; set; }

        public ReductionFile? Reduction { get; set; }

        public decimal? MinimumWithholding { get; set; }

        public decimal? FgtsRate { get; set; }

        public decimal? TransportVoucherRate { get; set; }

        public decimal? MonthlyHours { get; set; }

        public decimal? MonthlyDays { get; set; }

        public decimal? Overtime50Multiplier { get; set; }

        public decimal? Overtime100Multiplier { get; set; }

        public decimal? OvertimeAlertRate { get; set; }
    }

    private sealed class InssFile
    {
        public decimal? Ceiling { get; set; }

        public decimal? Rate { get; set; }
    }

    private sealed class IrrfFile
    {
        public decimal? Ceiling { get; set; }

        public decimal? Rate { get; set; }

        public decimal? Deduction { get; set; }
    }

    private sealed class ReductionFile
    {
        public decimal? FullIncomeLimit { get; set; }

        public decimal? FullAmount { get; set; }

        public decimal? PartialIncomeLimit { get; set; }

        public decimal? PartialConstant { get; set; }

        public decimal? PartialFactor { get; set; }
    }
}
