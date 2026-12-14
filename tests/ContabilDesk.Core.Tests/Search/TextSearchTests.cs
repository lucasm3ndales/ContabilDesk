using AwesomeAssertions;
using ContabilDesk.Core.Search;

namespace ContabilDesk.Core.Tests.Search;

public class TextSearchTests
{
    [Theory]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData("agua", true)]
    [InlineData("  ÁGUA   energia ", true)]
    [InlineData("energia 4.1", true)]
    [InlineData("energia gas", false)]
    public void Matches_RequiresEveryTermInSomeFieldIgnoringCaseAndAccents(string search, bool expected) =>
        TextSearch.Matches(search, ["Energia e água", "4.1.1.02"]).Should().Be(expected);

    [Fact]
    public void CreateOrder_ComparesNumbersInsideTextByValue()
    {
        string[] codes = ["1.1.10.01", "1.1.2.01", "Álcool", "abacaxi"];

        codes.OrderBy(code => code, TextSearch.CreateOrder()).Should().Equal("1.1.2.01", "1.1.10.01", "abacaxi", "Álcool");
    }
}
