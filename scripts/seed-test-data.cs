#:property PublishAot=false
#:project ../src/ContabilDesk.Data/ContabilDesk.Data.csproj
#:project ../tests/ContabilDesk.Tests.Shared/ContabilDesk.Tests.Shared.csproj

using System.Globalization;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.History;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Payroll;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Validation;
using ContabilDesk.Data;
using ContabilDesk.Data.Storage;
using ContabilDesk.Tests.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

var options = SeedOptions.Parse(args);

if (options.ShowHelp)
{
    Console.WriteLine(SeedOptions.HelpText);
    return 0;
}

var tablesFolder = SeedPaths.FindTablesFolder();

if (tablesFolder is null)
{
    Console.Error.WriteLine("Não encontrei a pasta tables do repositório. Rode o script de dentro do repositório.");
    return 1;
}

var services = new ServiceCollection();
services.AddData(options.DatabasePath);
services.AddSingleton<IAccountingFiles>(new JsonAccountingTablesProvider([tablesFolder]));
services.AddSingleton<LedgerService>();
services.AddSingleton<IAccountingTablesProvider>(provider => provider.GetRequiredService<LedgerService>());
services.AddSingleton(TimeProvider.System);
services.AddSingleton<NotificationService>();
services.AddSingleton<CompanyService>();
services.AddSingleton<PeriodService>();
services.AddSingleton<InvoiceService>();
services.AddSingleton<StatementService>();
services.AddSingleton<ReconciliationService>();
services.AddSingleton<IPayrollTablesProvider>(new JsonPayrollTablesProvider(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(options.DatabasePath))!, "tables"), tablesFolder));
services.AddSingleton<PayrollService>();
services.AddSingleton<IDocumentProcessor>(provider => provider.GetRequiredService<InvoiceService>());
services.AddSingleton<IDocumentProcessor>(provider => provider.GetRequiredService<StatementService>());
services.AddSingleton<IDocumentProcessor>(provider => provider.GetRequiredService<PayrollService>());
services.AddSingleton<DocumentService>();
services.AddSingleton<HistoryService>();

await using var provider = services.BuildServiceProvider();
await DatabaseInitializer.InitializeAsync(provider.GetRequiredService<IDbContextFactory<ContabilDeskContext>>(), options.DatabasePath);

var seeder = new Seeder(
    provider.GetRequiredService<CompanyService>(),
    provider.GetRequiredService<PeriodService>(),
    provider.GetRequiredService<DocumentService>(),
    provider.GetRequiredService<ReconciliationService>(),
    provider.GetRequiredService<NotificationService>(),
    TimeProvider.System,
    options);

return await seeder.RunAsync();

internal sealed record SeedOptions(string DatabasePath, int Months, bool Force, bool ShowHelp)
{
    public const string HelpText = """
        Alimenta o banco do ContabilDesk com empresas e documentos FICTÍCIOS para testar as telas.

        Uso: dotnet run scripts/seed-test-data.cs -- [opções]

          --database <caminho>   Banco de destino. Padrão: o mesmo banco do aplicativo.
          --months <número>      Quantas competências fechadas gerar (1 a 12). Padrão: 3.
          --force                Permite gravar mesmo se o banco já tiver empresas que não são de teste.
          --help                 Mostra esta ajuda.

        O script só acrescenta dados: nunca apaga nada. Rodar duas vezes não duplica (empresas e
        arquivos repetidos são reconhecidos). Para um banco separado do real, rode com a variável
        XDG_DATA_HOME apontando para uma pasta temporária, tanto aqui quanto no aplicativo.
        """;

    public static SeedOptions Parse(string[] arguments)
    {
        var databasePath = DatabaseLocation.DefaultPath();
        var months = 3;
        var force = false;
        var showHelp = false;

        for (var index = 0; index < arguments.Length; index++)
        {
            switch (arguments[index])
            {
                case "--database" when index + 1 < arguments.Length:
                    databasePath = Path.GetFullPath(arguments[++index]);
                    break;
                case "--months" when index + 1 < arguments.Length && int.TryParse(arguments[index + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed is >= 1 and <= 12:
                    months = parsed;
                    index++;
                    break;
                case "--force":
                    force = true;
                    break;
                default:
                    showHelp = true;
                    break;
            }
        }

        return new SeedOptions(databasePath, months, force, showHelp);
    }
}

internal static class SeedPaths
{
    public static string? FindTablesFolder()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var directory = new DirectoryInfo(start);

            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "ContabilDesk.sln")) && Directory.Exists(Path.Combine(directory.FullName, "tables")))
                {
                    return Path.Combine(directory.FullName, "tables");
                }

                directory = directory.Parent;
            }
        }

        return null;
    }
}

internal sealed record CompanyProfile(string LegalName, string BaseDigits, TaxRegime Regime, SimplesAnnex? Annex, decimal? PresumedProfitRate, decimal? Rbt12, bool IsActive)
{
    public string Cnpj => SeedCnpj.Complete(BaseDigits);
}

internal static class SeedCnpj
{
    private static readonly int[] FirstWeights = [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
    private static readonly int[] SecondWeights = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];

    public static string Complete(string baseDigits)
    {
        var first = Digit(baseDigits, FirstWeights);
        var second = Digit(baseDigits + first, SecondWeights);

        return baseDigits + first + second;
    }

    private static char Digit(string digits, int[] weights)
    {
        var sum = digits.Select((character, index) => (character - '0') * weights[index]).Sum();
        var remainder = sum % 11;

        return (char)('0' + (remainder < 2 ? 0 : 11 - remainder));
    }
}

internal sealed class Seeder(
    CompanyService companies,
    PeriodService periods,
    DocumentService documents,
    ReconciliationService reconciliation,
    NotificationService notifications,
    TimeProvider timeProvider,
    SeedOptions options)
{
    private static readonly CompanyProfile Bakery = new("Padaria Pão Quente Ltda (TESTE)", "112223330001", TaxRegime.SimplesNacional, SimplesAnnex.I, null, 1_800_000m, true);
    private static readonly CompanyProfile Consulting = new("Consultoria Horizonte S/S (TESTE)", "900001010001", TaxRegime.LucroPresumido, null, 32m, null, true);
    private static readonly CompanyProfile Factory = new("Indústria Metalúrgica Aurora S/A (TESTE)", "114447770001", TaxRegime.LucroReal, null, null, null, true);
    private static readonly CompanyProfile Inactive = new("Mercearia Encerrada Ltda (TESTE)", "987654320001", TaxRegime.SimplesNacional, SimplesAnnex.I, null, 300_000m, false);

    private static readonly string[] SupplierBaseDigits = ["223334440001", "334445550001", "445556660001"];

    private readonly string _workFolder = Path.Combine(Path.GetTempPath(), $"contabildesk-seed-{Guid.NewGuid():N}");
    private int _fileCounter;

    private int _imported;
    private int _duplicated;
    private int _rejected;
    private int _failed;

    public async Task<int> RunAsync()
    {
        Console.WriteLine($"Banco: {options.DatabasePath}");

        var all = new[] { Bakery, Consulting, Factory, Inactive };
        var existing = await companies.ListAsync(new CompanyFilter());
        var existingInactive = await companies.ListAsync(new CompanyFilter { InactiveOnly = true });
        var seedCnpjs = all.Select(profile => profile.Cnpj).ToHashSet();
        var foreign = existing.Concat(existingInactive).Where(company => !seedCnpjs.Contains(company.Cnpj)).ToList();

        if (foreign.Count > 0 && !options.Force)
        {
            Console.Error.WriteLine($"O banco já tem {foreign.Count} empresa(s) que não são de teste. Nada foi gravado.");
            Console.Error.WriteLine("Use --database para outro arquivo, XDG_DATA_HOME para um ambiente separado, ou --force para acrescentar mesmo assim.");
            return 2;
        }

        Directory.CreateDirectory(_workFolder);

        try
        {
            var months = ClosedMonths();
            Console.WriteLine($"Competências: {string.Join(", ", months.Select(month => $"{month.Month:00}/{month.Year}"))}");

            foreach (var profile in new[] { Bakery, Consulting, Factory, Inactive })
            {
                var company = await EnsureCompanyAsync(profile);

                if (profile.IsActive)
                {
                    await SeedCompanyAsync(company, profile, months);
                }
            }

            await notifications.PublishAsync(NotificationKind.Info, "Dados de teste carregados", $"{_imported} arquivo(s) importado(s) pelo script de dados de teste.", highlight: false);
        }
        finally
        {
            Directory.Delete(_workFolder, recursive: true);
        }

        Console.WriteLine();
        Console.WriteLine($"Arquivos importados: {_imported}; duplicados ignorados: {_duplicated}; recusados: {_rejected}; com erro de leitura (esperado nos casos de teste): {_failed}.");
        Console.WriteLine("Pronto. Abra o aplicativo e escolha uma das empresas marcadas com (TESTE).");

        return 0;
    }

    private List<YearMonth> ClosedMonths()
    {
        var current = YearMonth.From(timeProvider.GetLocalNow());

        return Enumerable.Range(1, options.Months).Select(offset => current.AddMonths(-offset)).OrderBy(month => month).ToList();
    }

    private async Task<Company> EnsureCompanyAsync(CompanyProfile profile)
    {
        var all = (await companies.ListAsync(new CompanyFilter())).Concat(await companies.ListAsync(new CompanyFilter { InactiveOnly = true }));
        var found = all.FirstOrDefault(company => company.Cnpj == profile.Cnpj);

        if (found is not null)
        {
            Console.WriteLine($"Empresa já existe: {profile.LegalName}");
            return found;
        }

        var company = new Company
        {
            Cnpj = profile.Cnpj,
            LegalName = profile.LegalName,
            TaxRegime = profile.Regime,
            Annex = profile.Annex,
            PresumedProfitRate = profile.PresumedProfitRate,
            Rbt12 = profile.Rbt12,
            IsActive = true
        };

        var result = await companies.SaveAsync(company);

        if (!result.IsSuccess)
        {
            throw new InvalidOperationException($"{profile.LegalName}: {string.Join("; ", result.Errors.Select(error => error.Message))}");
        }

        if (!profile.IsActive)
        {
            await companies.SetActiveAsync(company.Id, false);
        }

        Console.WriteLine($"Empresa criada: {profile.LegalName} ({Cnpj.Format(profile.Cnpj)})");
        return company;
    }

    private async Task SeedCompanyAsync(Company company, CompanyProfile profile, IReadOnlyList<YearMonth> months)
    {
        var random = new Random((int)(long.Parse(profile.BaseDigits, CultureInfo.InvariantCulture) % int.MaxValue));
        var state = new NumberingState();
        var monthlyPeriods = new Dictionary<YearMonth, Period>();
        string? firstFile = null;

        for (var index = 0; index < months.Count; index++)
        {
            var month = months[index];
            var period = await periods.EnsureAsync(company.Id, month);
            monthlyPeriods[month] = period;
            var isLatest = index == months.Count - 1;
            var files = profile == Bakery ? BuildBakeryMonth(company, month, index, random, state)
                : profile == Consulting ? BuildConsultingMonth(company, month, index, isLatest, random, state)
                : BuildFactoryMonth(company, month, index, random, state);

            await ImportAsync(company, period, month, files);
            firstFile ??= files[0];
        }

        if (profile == Bakery && firstFile is not null)
        {
            await ImportDuplicateAsync(company, monthlyPeriods[months[0]], firstFile);
        }

        for (var index = 0; index < months.Count; index++)
        {
            var isOldestOfBakery = profile == Bakery && index == 0;

            if (isOldestOfBakery)
            {
                continue;
            }

            var summary = await reconciliation.RunAsync(company, monthlyPeriods[months[index]]);
            Console.WriteLine($"  {months[index].Month:00}/{months[index].Year} conciliado: {summary.Total} movimento(s), {summary.CustomerReceipts} recebimento(s), {summary.SupplierPayments} pagamento(s), {summary.ByRule} por regra, {summary.Unclassified} sem classificação.");
        }

        if (profile == Bakery && months.Count > 1)
        {
            var journal = await reconciliation.ListJournalAsync(monthlyPeriods[months[1]].Id);

            foreach (var entry in journal.Take(2))
            {
                await reconciliation.ConfirmAsync(entry.Id, true);
            }
        }
    }

    private async Task ImportAsync(Company company, Period period, YearMonth month, IReadOnlyList<string> files)
    {
        var known = (await documents.ListAsync(period.Id, trashedOnly: false)).Select(document => document.OriginalName).ToHashSet();
        var pending = files.Where(file => !(file.EndsWith(".pdf", StringComparison.Ordinal) || file.EndsWith(".xlsx", StringComparison.Ordinal)) || !known.Contains(Path.GetFileName(file))).ToList();
        var results = await documents.ImportAsync(company, period, pending);

        foreach (var result in results)
        {
            switch (result.Outcome)
            {
                case DocumentImportOutcome.Added when result.Document?.Status == DocumentStatus.Failed:
                    _failed++;
                    break;
                case DocumentImportOutcome.Added:
                    _imported++;
                    break;
                case DocumentImportOutcome.Duplicate:
                    _duplicated++;
                    break;
                default:
                    _rejected++;
                    break;
            }
        }

        Console.WriteLine($"  {company.LegalName} {month.Month:00}/{month.Year}: {results.Count(result => result.IsAdded)} arquivo(s) adicionado(s) de {results.Count}.");
    }

    private async Task ImportDuplicateAsync(Company company, Period period, string path)
    {
        var results = await documents.ImportAsync(company, period, [path]);
        _duplicated += results.Count(result => result.Outcome == DocumentImportOutcome.Duplicate);
        Console.WriteLine($"  Reenvio do mesmo arquivo em {company.LegalName}: {results.Single().Message}");
    }

    private List<string> BuildBakeryMonth(Company company, YearMonth month, int index, Random random, NumberingState state)
    {
        var files = new List<string>();
        var entries = new List<OfxEntry>();
        var customers = new[] { "90000101000155", SeedCnpj.Complete("556667770001"), SeedCnpj.Complete("667778880001") };

        for (var count = 0; count < 5; count++)
        {
            if (count == 2 && index % 2 == 1)
            {
                state.Outgoing++;
            }

            var number = state.Outgoing++;
            var total = Money(random, 80, 2500);
            var day = Day(month, 3 + count * 5);
            files.Add(Write($"nfe-saida-{month}-{number}.xml", InvoiceSamples.Nfe(number, company.Cnpj, customers[count % customers.Length], Stamp(month, day), Format(total))));
            entries.Add(new OfxEntry(month, Math.Min(day + 1 + count % 3, 28), total, "PIX RECEBIDO CLIENTE " + number));
        }

        for (var count = 0; count < 2; count++)
        {
            var number = state.Incoming++;
            var total = Money(random, 300, 1800);
            var supplier = SeedCnpj.Complete(SupplierBaseDigits[count % SupplierBaseDigits.Length]);
            var day = Day(month, 6 + count * 9);
            files.Add(Write($"nfe-entrada-{month}-{number}.xml", InvoiceSamples.Nfe(number, supplier, company.Cnpj, Stamp(month, day), Format(total))));
            entries.Add(new OfxEntry(month, Math.Min(day + 2, 28), -total, "PAGAMENTO BOLETO FORNECEDOR " + number));
        }

        entries.Add(new OfxEntry(month, 5, -29.90m, "TARIFA PACOTE SERVICOS"));
        entries.Add(new OfxEntry(month, 7, -2500m, "PAGAMENTO ALUGUEL"));
        entries.Add(new OfxEntry(month, 9, -Money(random, 280, 640), "ENERGIA ELETRICA"));
        entries.Add(new OfxEntry(month, 20, -Money(random, 400, 900), "DAS SIMPLES NACIONAL"));
        entries.Add(new OfxEntry(month, 25, Money(random, 5, 30), "RENDIMENTO POUPANCA"));
        entries.Add(new OfxEntry(month, 18, -Money(random, 30, 200), "COMPRA MISTERIOSA " + month));

        if (index == 0)
        {
            files.Add(Write("arquivo-invalido.txt", "isto não é um documento fiscal"));
            files.Add(Write("nfe-de-outra-empresa.xml", InvoiceSamples.Nfe(number: 777, issuerCnpj: SeedCnpj.Complete("778889990001"), recipientCnpj: SeedCnpj.Complete("889990000001"), issuedAt: Stamp(month, 10), total: "100.00")));
        }

        files.Add(Write($"extrato-{month}.ofx", Ofx(company, entries)));
        files.Add(WritePayroll($"lancamentos_folha_{month}.xlsx",
            ["Ana Souza (TESTE)", 1800, 8, 0, 0, 0, 0, 220, 0],
            ["Bruno Lima (TESTE)", 2400, 45, 6, 1, 0, 80, 220, 2],
            ["Carla Dias (TESTE)", 6200, 0, 0, 0, 350, 0, 0, 1]));
        return files;
    }

    private List<string> BuildConsultingMonth(Company company, YearMonth month, int index, bool isLatest, Random random, NumberingState state)
    {
        var files = new List<string>();
        var entries = new List<OfxEntry>();
        var takers = new[] { "90000101000155", SeedCnpj.Complete("990001110001"), SeedCnpj.Complete("001112220001") };

        for (var count = 0; count < 3; count++)
        {
            var number = state.Outgoing++;
            var total = Money(random, 1500, 9000);
            var iss = Math.Round(total * 0.05m, 2);
            var retained = count % 2 == 0 ? "1" : "2";
            var day = Day(month, 4 + count * 8);
            files.Add(Write($"nfse-abrasf-{month}-{number}.xml", InvoiceSamples.NfseAbrasf(number, company.Cnpj, takers[count], $"{month}-{day:00}T09:00:00", Format(total), Format(iss), retained)));
            entries.Add(new OfxEntry(month, Math.Min(day + 3, 28), retained == "1" ? total - iss : total, "TED RECEBIDA TOMADOR " + number));
        }

        var nationalNumber = state.National++;
        var nationalTotal = Money(random, 2000, 7000);
        files.Add(Write($"nfse-nacional-{month}-{nationalNumber}.xml", InvoiceSamples.NfseNational(nationalNumber, company.Cnpj, takers[0], Stamp(month, 22), Format(nationalTotal), Format(Math.Round(nationalTotal * 0.03m, 2)))));
        entries.Add(new OfxEntry(month, 26, nationalTotal, "CRED NFSE NACIONAL " + nationalNumber));

        var incomingNumber = state.Incoming++;
        var incomingTotal = Money(random, 500, 2500);
        files.Add(Write($"nfe-entrada-{month}-{incomingNumber}.xml", InvoiceSamples.Nfe(incomingNumber, SeedCnpj.Complete(SupplierBaseDigits[0]), company.Cnpj, Stamp(month, 12), Format(incomingTotal))));
        entries.Add(new OfxEntry(month, 14, -incomingTotal, "PAGAMENTO BOLETO " + incomingNumber));

        entries.Add(new OfxEntry(month, 6, -45.50m, "TARIFA MANUTENCAO CONTA"));
        entries.Add(new OfxEntry(month, 10, -3500m, "PAGAMENTO ALUGUEL SALA"));
        entries.Add(new OfxEntry(month, 15, -Money(random, 1200, 2400), "HONORARIOS CONTABEIS"));
        entries.Add(new OfxEntry(month, 21, -Money(random, 15, 90), "IOF"));

        if (index == 0)
        {
            files.Add(Write($"nfse-fora-do-periodo-{month}.xml", InvoiceSamples.NfseAbrasf(state.Outgoing++, company.Cnpj, takers[0], $"{month.AddMonths(-1)}-15T09:00:00", "1000.00", "50.00", "2")));
        }

        if (isLatest)
        {
            files.Add(WritePdfStatement($"extrato-pdf-{month}.pdf", month, entries.Take(5).ToList()));
        }
        else
        {
            files.Add(Write($"extrato-{month}.ofx", Ofx(company, entries)));
        }

        files.Add(WritePayroll($"lancamentos_folha_{month}.xlsx",
            ["Diego Nunes (TESTE)", 4800, 0, 0, 0, 0, 0, 0, 0],
            ["Elisa Prado (TESTE)", 9500, 0, 0, 0, 0, 120, 0, 2]));
        return files;
    }

    private List<string> BuildFactoryMonth(Company company, YearMonth month, int index, Random random, NumberingState state)
    {
        var files = new List<string>();
        var entries = new List<OfxEntry>();

        for (var count = 0; count < 2; count++)
        {
            var number = state.Outgoing++;
            var total = Money(random, 15000, 60000);
            var day = Day(month, 8 + count * 10);
            files.Add(Write($"nfe-saida-{month}-{number}.xml", InvoiceSamples.Nfe(number, company.Cnpj, SeedCnpj.Complete("112220000001"), Stamp(month, day), Format(total))));
            entries.Add(new OfxEntry(month, Math.Min(day + 5, 28), total, "CREDITO COBRANCA " + number));
        }

        var incomingNumber = state.Incoming++;
        var incomingTotal = Money(random, 8000, 30000);
        files.Add(Write($"nfe-entrada-{month}-{incomingNumber}.xml", InvoiceSamples.Nfe(incomingNumber, SeedCnpj.Complete(SupplierBaseDigits[1]), company.Cnpj, Stamp(month, 5), Format(incomingTotal))));
        entries.Add(new OfxEntry(month, 12, -incomingTotal, "PAGAMENTO FORNECEDOR " + incomingNumber));

        entries.Add(new OfxEntry(month, 4, -89.90m, "TARIFA PACOTE EMPRESARIAL"));
        entries.Add(new OfxEntry(month, 16, -Money(random, 2500, 4500), "ENERGIA ELETRICA INDUSTRIAL"));
        entries.Add(new OfxEntry(month, 20, -Money(random, 3000, 8000), "SALARIO FOLHA"));
        entries.Add(new OfxEntry(month, 27, -Money(random, 100, 500), "TRANSFERENCIA SEM IDENTIFICACAO"));

        if (index == 0)
        {
            files.Add(Write("planilha-qualquer.csv", "coluna1;coluna2"));
        }

        files.Add(Write($"extrato-{month}.ofx", Ofx(company, entries)));
        return files;
    }

    private string Write(string name, string content)
    {
        var path = Path.Combine(_workFolder, $"{++_fileCounter:0000}-{name}");
        File.WriteAllText(path, content, new System.Text.UTF8Encoding(false));
        return path;
    }

    private string WritePayroll(string name, params object?[][] rows)
    {
        var path = Path.Combine(_workFolder, $"{++_fileCounter:0000}-{name}");
        File.WriteAllBytes(path, PayrollSamples.Spreadsheet(rows));
        return path;
    }

    private string WritePdfStatement(string name, YearMonth month, IReadOnlyList<OfxEntry> entries)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        var y = 780.0;

        page.AddText($"Extrato conta corrente - {month}", 11, new PdfPoint(40, y), font);

        foreach (var entry in entries)
        {
            y -= 16;
            var amount = Math.Abs(entry.Amount).ToString("N2", CultureInfo.GetCultureInfo("pt-BR"));
            var line = $"{entry.Day:00}/{month.Month:00}/{month.Year} {entry.Memo} {amount} {(entry.Amount < 0 ? "D" : "C")}";
            page.AddText(line, 10, new PdfPoint(40, y), font);
        }

        var path = Path.Combine(_workFolder, $"{++_fileCounter:0000}-{name}");
        File.WriteAllBytes(path, builder.Build());
        return path;
    }

    private static string Ofx(Company company, IReadOnlyList<OfxEntry> entries)
    {
        var lines = entries
            .OrderBy(entry => entry.Day)
            .Select((entry, position) => (
                $"{entry.Month.Year}{entry.Month.Month:00}{entry.Day:00}",
                entry.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                $"{company.Cnpj[^6..]}{entry.Month.Year}{entry.Month.Month:00}{position:000}",
                entry.Memo))
            .ToArray();

        return InvoiceSamples.Ofx(lines);
    }

    private static decimal Money(Random random, int minimum, int maximum) =>
        Math.Round(minimum + (decimal)random.NextDouble() * (maximum - minimum), 2);

    private static string Format(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    private static int Day(YearMonth month, int day) => Math.Min(day, DateTime.DaysInMonth(month.Year, month.Month));

    private static string Stamp(YearMonth month, int day) => $"{month.Year}-{month.Month:00}-{Math.Min(day, 28):00}T10:00:00-03:00";
}

internal sealed record OfxEntry(YearMonth Month, int Day, decimal Amount, string Memo);

internal sealed class NumberingState
{
    public int Outgoing { get; set; } = 1;

    public int Incoming { get; set; } = 9000;

    public long National { get; set; } = 1;
}
