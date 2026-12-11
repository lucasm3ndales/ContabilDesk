using System.Globalization;
using AwesomeAssertions;
using ContabilDesk.UI.Controls;

namespace ContabilDesk.UI.Tests.Controls;

public class NumberMaskTests
{
    private static readonly CultureInfo Culture = new("pt-BR");

    [Theory]
    [InlineData("1234,5", "1.234,50")]
    [InlineData("1234", "1.234,00")]
    [InlineData("1.234,56", "1.234,56")]
    [InlineData("0,5", "0,50")]
    [InlineData("4800000", "4.800.000,00")]
    public void Format_Money_GroupsThousandsAndAlwaysShowsCents(string typed, string expected)
    {
        NumberMask.Format(typed, NumberKind.Money, Culture).Should().Be(expected);
    }

    [Theory]
    [InlineData("32", "32")]
    [InlineData("7,50", "7,5")]
    [InlineData("7,5", "7,5")]
    [InlineData("0,25", "0,25")]
    public void Format_Percent_TrimsUselessZeros(string typed, string expected)
    {
        NumberMask.Format(typed, NumberKind.Percent, Culture).Should().Be(expected);
    }

    [Theory]
    [InlineData("1234.56", NumberKind.Money)]
    [InlineData("7.5", NumberKind.Percent)]
    [InlineData("abc", NumberKind.Money)]
    [InlineData("1,2,3", NumberKind.Money)]
    [InlineData("1.000", NumberKind.Percent)]
    public void Format_LeavesAmbiguousTextUntouchedSoTheErrorIsShown(string typed, NumberKind kind)
    {
        NumberMask.Format(typed, kind, Culture).Should().Be(typed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Format_KeepsBlankAsIs(string? typed)
    {
        NumberMask.Format(typed, NumberKind.Money, Culture).Should().Be(typed ?? string.Empty);
    }

    [Fact]
    public void RemoveInvalidCharacters_KeepsDigitsAndSeparatorsAndTracksCaret()
    {
        var cleaned = NumberMask.RemoveInvalidCharacters("R$ 1a2.3,4x", 5, out var caret);

        cleaned.Should().Be("12.3,4");
        caret.Should().Be(1);
    }

    [Fact]
    public void RemoveInvalidCharacters_CaretAtEndStaysAtEnd()
    {
        NumberMask.RemoveInvalidCharacters("12x", 3, out var caret).Should().Be("12");
        caret.Should().Be(2);
    }
}
