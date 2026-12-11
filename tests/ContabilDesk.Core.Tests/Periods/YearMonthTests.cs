using AwesomeAssertions;
using ContabilDesk.Core.Periods;

namespace ContabilDesk.Core.Tests.Periods;

public class YearMonthTests
{
    [Theory]
    [InlineData("2026-11", 2026, 11)]
    [InlineData(" 2026-01 ", 2026, 1)]
    [InlineData("2026-1", 2026, 1)]
    public void TryParse_AcceptsYearAndMonth(string text, int year, int month)
    {
        YearMonth.TryParse(text, out var value).Should().BeTrue();
        value.Should().Be(new YearMonth(year, month));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2026")]
    [InlineData("2026-13")]
    [InlineData("2026-00")]
    [InlineData("abcd-11")]
    [InlineData("2026-11-01")]
    [InlineData("-2026-11")]
    public void TryParse_RejectsInvalidText(string? text)
    {
        YearMonth.TryParse(text, out _).Should().BeFalse();
    }

    [Fact]
    public void ToString_UsesZeroPaddedFormat()
    {
        new YearMonth(2026, 3).ToString().Should().Be("2026-03");
    }

    [Theory]
    [InlineData(2026, 11, -1, 2026, 10)]
    [InlineData(2026, 1, -1, 2025, 12)]
    [InlineData(2026, 12, 1, 2027, 1)]
    [InlineData(2026, 5, 18, 2027, 11)]
    public void AddMonths_CrossesYearBoundaries(int year, int month, int count, int expectedYear, int expectedMonth)
    {
        new YearMonth(year, month).AddMonths(count).Should().Be(new YearMonth(expectedYear, expectedMonth));
    }

    [Fact]
    public void CompareTo_OrdersChronologically()
    {
        new YearMonth(2025, 12).CompareTo(new YearMonth(2026, 1)).Should().BeNegative();
        new YearMonth(2026, 3).CompareTo(new YearMonth(2026, 3)).Should().Be(0);
    }

    [Fact]
    public void From_UsesTheGivenDate()
    {
        YearMonth.From(new DateTimeOffset(2026, 12, 11, 10, 0, 0, TimeSpan.FromHours(-3))).Should().Be(new YearMonth(2026, 12));
    }
}
