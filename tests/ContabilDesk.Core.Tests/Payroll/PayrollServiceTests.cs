using ContabilDesk.Core.History;
using AwesomeAssertions;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Payroll;
using ContabilDesk.Core.Periods;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Payroll;

public sealed class PayrollServiceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 30, 0, TimeSpan.FromHours(-3));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contabildesk-payroll-{Guid.NewGuid():N}");
    private readonly FakeDocumentRepository _documents = new();
    private readonly FakeDocumentStorage _storage = new();
    private readonly FakePayrollRepository _records = new();
    private readonly FakePayrollTablesProvider _tables = new();
    private readonly FakeIssueRepository _issues = new();
    private readonly PayrollService _payroll;
    private readonly DocumentService _service;
    private readonly Company _company = new() { Id = 1, Cnpj = "11222333000181", LegalName = "Padaria" };
    private readonly Period _period = new() { Id = 10, CompanyId = 1, YearMonth = new YearMonth(2026, 11) };

    public PayrollServiceTests()
    {
        Directory.CreateDirectory(_folder);
        var time = new FixedTimeProvider(Now);
        _payroll = new PayrollService(_records, _tables, _issues, _documents, _storage, new HistoryService(new FakeProcessingRunRepository(), new FakePeriodRepository(), new FakeCompanyRepository(), _documents, time), time);
        _service = new DocumentService(_documents, _storage, [_payroll], new HistoryService(new FakeProcessingRunRepository(), new FakePeriodRepository(), new FakeCompanyRepository(), _documents, time), time);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private async Task<Document> ImportAsync(string name, Period period, params object?[][] rows)
    {
        var path = Path.Combine(_folder, name);
        await File.WriteAllBytesAsync(path, PayrollSamples.Spreadsheet(rows));
        var results = await _service.ImportAsync(_company, period, [path]);
        return results.Single().Document!;
    }

    private Task<Document> ImportAsync(params object?[][] rows) => ImportAsync("folha.xlsx", _period, rows);

    private IEnumerable<string> Codes => _issues.Stored.Select(issue => issue.Code);

    [Fact]
    public async Task Import_CalculatesAndValidatesTheSpreadsheet()
    {
        var document = await ImportAsync(["Bia", 3000], ["Ana", 6000]);

        document.Kind.Should().Be(DocumentKind.Payroll);
        document.Status.Should().Be(DocumentStatus.Validated);
        document.Message.Should().Be("2 funcionário(s) calculado(s)");
        var listed = await _payroll.ListAsync(_period.Id);
        listed.Select(record => record.EmployeeName).Should().Equal("Ana", "Bia");
        listed.Should().OnlyContain(record => record.GrossPay > 0 && !record.IsOutsideValidity && record.DocumentId == document.Id);
        _issues.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Import_RaisesIssuesForWhatNeedsChecking()
    {
        await ImportAsync(["Ana", 2000, 50, 0, 0, 100], ["Bia", 2000, 0, 0, 0, 0, 3000]);

        Codes.Should().BeEquivalentTo(
            PayrollIssueCodes.HighOvertime,
            PayrollIssueCodes.NegativeNetPay,
            PayrollIssueCodes.WeeklyRest,
            PayrollIssueCodes.OtherEarnings);
        _issues.Stored.Should().OnlyContain(issue => issue.Area == IssueArea.Payroll && issue.PeriodId == _period.Id);
    }

    [Fact]
    public async Task Import_WarnsWhenNoTableCoversTheMonth()
    {
        var period = new Period { Id = 11, CompanyId = 1, YearMonth = new YearMonth(2027, 1) };

        await ImportAsync("folha.xlsx", period, ["Ana", 3000]);

        _issues.Stored.Should().ContainSingle().Which.Severity.Should().Be(IssueSeverity.High);
        Codes.Should().Equal(PayrollIssueCodes.OutsideValidity);
        _records.Stored.Should().OnlyContain(record => record.IsOutsideValidity);
    }

    [Fact]
    public async Task Import_MarksTheDocumentWhenARowIsInvalid()
    {
        var document = await ImportAsync(["Ana", 3000], ["Bia", "abc"]);

        document.Status.Should().Be(DocumentStatus.Failed);
        document.Message.Should().StartWith("Linha 3");
        _records.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Import_FlagsAnEmployeeSentTwiceUntilTheOldFileIsTrashed()
    {
        var first = await ImportAsync("folha.xlsx", _period, ["Ana Souza", 3000]);
        await ImportAsync("folha-corrigida.xlsx", _period, ["ana souza", 3200]);

        Codes.Should().Equal(PayrollIssueCodes.RepeatedEmployee);

        await _service.TrashAsync(first.Id);
        var summary = await _payroll.RecalculateAsync(_company, _period);

        summary.Should().Be(new PayrollSummary(1, 1, 0));
        (await _payroll.ListAsync(_period.Id)).Should().ContainSingle().Which.Salary.Should().Be(3200m);
        _issues.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Recalculate_UsesTheCurrentTablesAndKeepsReviewedIssues()
    {
        var period = new Period { Id = 11, CompanyId = 1, YearMonth = new YearMonth(2027, 1) };
        await ImportAsync("folha.xlsx", period, ["Ana", 3000]);
        var reviewed = _issues.Stored.Single().Clone();
        reviewed.IsReviewed = true;
        await _issues.UpdateAsync(reviewed);
        _tables.Tables = [PayrollSamples.Table2026 with { ValidityStart = new YearMonth(2027, 1), ValidityEnd = new YearMonth(2027, 12), FgtsRate = 0.10m }];

        await _payroll.RecalculateAsync(_company, period);

        var record = _records.Stored.Should().ContainSingle().Subject;
        (record.Fgts, record.IsOutsideValidity).Should().Be((300m, false));
        _issues.Stored.Should().ContainSingle().Which.IsReviewed.Should().BeTrue();
    }

    [Fact]
    public async Task Recalculate_ChangesNothingWhenTheTablesAreInvalid()
    {
        await ImportAsync(["Ana", 3000]);
        _tables.FailWith = new PayrollTablesException("Tabelas inválidas.");

        var recalculate = () => _payroll.RecalculateAsync(_company, _period);

        await recalculate.Should().ThrowAsync<PayrollTablesException>();
        _records.Stored.Should().ContainSingle();
        _documents.Stored.Single().Status.Should().Be(DocumentStatus.Validated);
    }

    [Fact]
    public async Task Move_RecalculatesInTheTargetMonth()
    {
        var document = await ImportAsync(["Ana", 3000]);
        var target = new Period { Id = 11, CompanyId = 1, YearMonth = new YearMonth(2027, 1) };

        var result = await _service.MoveAsync(_company, _period, target, document.Id);

        result.IsMoved.Should().BeTrue();
        _records.Stored.Should().ContainSingle().Which.PeriodId.Should().Be(11);
        _issues.Stored.Should().ContainSingle().Which.PeriodId.Should().Be(11);
    }
}
