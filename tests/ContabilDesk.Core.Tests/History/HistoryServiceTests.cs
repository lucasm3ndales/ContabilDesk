using AwesomeAssertions;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.History;
using ContabilDesk.Core.Periods;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.History;

public sealed class HistoryServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 30, 0, TimeSpan.FromHours(-3));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-history-{Guid.NewGuid():N}");
    private readonly FakeProcessingRunRepository _runs = new();
    private readonly FakePeriodRepository _periods = new();
    private readonly FakeCompanyRepository _companies = new();
    private readonly FakeDocumentRepository _documents = new();

    public HistoryServiceTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private HistoryService Create(RunOrigin origin = RunOrigin.User) =>
        new(_runs, _periods, _companies, _documents, new FixedTimeProvider(Now), origin);

    private async Task<(Company Company, Period Period)> SeedAsync()
    {
        var company = new Company { Cnpj = InvoiceSamples.CompanyCnpj, LegalName = "Padaria" };
        await _companies.AddAsync(company);
        var period = new Period { CompanyId = company.Id, YearMonth = new YearMonth(2026, 11) };
        await _periods.AddAsync(period);

        return (company, period);
    }

    [Fact]
    public async Task Record_KeepsTheOriginTheTimeAndTheMessage()
    {
        var (_, period) = await SeedAsync();

        await Create(RunOrigin.Agent).RecordAsync(period.Id, RunKind.Payroll, "Folha recalculada", isSuccess: false);

        var run = _runs.Stored.Single();
        (run.Origin, run.Kind, run.IsSuccess, run.Message, run.ExecutedAt).Should()
            .Be((RunOrigin.Agent, RunKind.Payroll, false, "Folha recalculada", Now.DateTime));
    }

    [Fact]
    public async Task Record_CutsALongMessage()
    {
        await Create().RecordAsync(1, RunKind.Import, new string('a', 900));

        _runs.Stored.Single().Message.Should().HaveLength(HistoryService.MessageMaxLength);
    }

    [Fact]
    public async Task Record_NeverFailsTheOperationThatCalledIt()
    {
        _runs.FailWith = new InvalidOperationException("banco");

        var record = () => Create().RecordAsync(1, RunKind.Import, "envio");

        await record.Should().NotThrowAsync();
    }

    [Fact]
    public async Task List_JoinsCompanyAndPeriodNewestFirst()
    {
        var (company, period) = await SeedAsync();
        var history = Create();
        await history.RecordAsync(period.Id, RunKind.Import, "primeiro");
        await history.RecordAsync(period.Id, RunKind.Reconciliation, "segundo");

        var listed = await history.ListAsync();

        listed.Select(entry => entry.Run.Message).Should().Equal("segundo", "primeiro");
        listed.Should().OnlyContain(entry => entry.Company.Id == company.Id && entry.Period.Id == period.Id);
    }

    [Fact]
    public async Task ImportTrashAndRestore_AreRecordedAndTheTrashListsTheFile()
    {
        var (company, period) = await SeedAsync();
        var history = Create();
        var service = new DocumentService(_documents, new FakeDocumentStorage(), [], history, new FixedTimeProvider(Now));
        var path = Path.Combine(_folder, "nota.xml");
        await File.WriteAllTextAsync(path, InvoiceSamples.Nfe());
        var document = (await service.ImportAsync(company, period, [path])).Single().Document!;

        await service.TrashAsync(document.Id);
        var trashed = await history.ListTrashAsync();
        await service.RestoreAsync(document.Id);

        trashed.Should().ContainSingle().Which.Document.OriginalName.Should().Be("nota.xml");
        (await history.ListTrashAsync()).Should().BeEmpty();
        _runs.Stored.Select(run => run.Kind).Should().Equal(RunKind.Import, RunKind.Trash, RunKind.Restore);
        _runs.Stored[0].Message.Should().Be("1 arquivo(s) guardado(s), 0 com atenção: nota.xml");
    }
}
