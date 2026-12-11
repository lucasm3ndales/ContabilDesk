using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Periods;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Periods;

public class PeriodServiceTests
{
    private readonly FakePeriodRepository _repository = new();
    private readonly PeriodService _service;

    public PeriodServiceTests()
    {
        _service = new PeriodService(_repository);
    }

    [Fact]
    public async Task Ensure_CreatesTheOpenPeriodTheFirstTime()
    {
        var period = await _service.EnsureAsync(1, new YearMonth(2026, 11));

        period.Id.Should().BePositive();
        period.CompanyId.Should().Be(1);
        period.YearMonth.Should().Be(new YearMonth(2026, 11));
        period.Status.Should().Be(PeriodStatus.Open);
        _repository.Stored.Should().ContainSingle();
    }

    [Fact]
    public async Task Ensure_ReturnsTheSameOneTheNextTimes()
    {
        var first = await _service.EnsureAsync(1, new YearMonth(2026, 11));
        var second = await _service.EnsureAsync(1, new YearMonth(2026, 11));

        second.Id.Should().Be(first.Id);
        _repository.Stored.Should().ContainSingle();
    }

    [Fact]
    public async Task Ensure_KeepsPeriodsSeparatedByCompanyAndMonth()
    {
        var a = await _service.EnsureAsync(1, new YearMonth(2026, 11));
        var b = await _service.EnsureAsync(2, new YearMonth(2026, 11));
        var c = await _service.EnsureAsync(1, new YearMonth(2026, 12));

        new[] { a.Id, b.Id, c.Id }.Distinct().Should().HaveCount(3);
    }
}
