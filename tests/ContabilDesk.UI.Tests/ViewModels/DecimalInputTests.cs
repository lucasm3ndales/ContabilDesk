using System.Globalization;
using AwesomeAssertions;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Tests.ViewModels;

public class DecimalInputTests
{
    private static readonly CultureInfo Culture = new("pt-BR");

    [Theory]
    [InlineData("1234,56", true, 1234.56)]
    [InlineData("1.234,56", true, 1234.56)]
    [InlineData("1.234.567", true, 1234567)]
    [InlineData("0,5", true, 0.5)]
    [InlineData("12", true, 12)]
    [InlineData("12", false, 12)]
    [InlineData("12,75", false, 12.75)]
    public void TryParse_AcceptsBrazilianFormats(string text, bool grouping, double expected)
    {
        DecimalInput.TryParse(text, grouping, Culture, out var value).Should().BeTrue();
        value.Should().Be((decimal)expected);
    }

    [Theory]
    [InlineData("1234.56", true)]
    [InlineData("7.5", true)]
    [InlineData("12.34.56", true)]
    [InlineData("1.2345", true)]
    [InlineData("1,2,3", true)]
    [InlineData("1.000", false)]
    [InlineData("-1", true)]
    [InlineData("1e3", true)]
    [InlineData("abc", true)]
    [InlineData("1,", true)]
    [InlineData(",5", true)]
    [InlineData("99999999999999999999999999999999", true)]
    public void TryParse_RejectsAmbiguousOrMalformedText(string text, bool grouping)
    {
        DecimalInput.TryParse(text, grouping, Culture, out var value).Should().BeFalse();
        value.Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryParse_TreatsBlankAsEmptyValue(string? text)
    {
        DecimalInput.TryParse(text, true, Culture, out var value).Should().BeTrue();
        value.Should().BeNull();
    }
}
