using AwesomeAssertions;
using ContabilDesk.UI.Controls;

namespace ContabilDesk.UI.Tests.Controls;

public class MaskPatternTests
{
    private static readonly MaskPattern Cnpj = new("AA.AAA.AAA/AAAA-00");

    [Theory]
    [InlineData("", "")]
    [InlineData("1", "1")]
    [InlineData("11", "11")]
    [InlineData("112", "11.2")]
    [InlineData("11222", "11.222")]
    [InlineData("112223", "11.222.3")]
    [InlineData("11222333", "11.222.333")]
    [InlineData("112223330", "11.222.333/0")]
    [InlineData("112223330001", "11.222.333/0001")]
    [InlineData("1122233300018", "11.222.333/0001-8")]
    [InlineData("11222333000181", "11.222.333/0001-81")]
    public void Format_AddsSeparatorsOnlyWhenThereIsAnotherCharacter(string typed, string expected)
    {
        Cnpj.Format(typed).Should().Be(expected);
    }

    [Theory]
    [InlineData("11.222.333/0001-81", "11.222.333/0001-81")]
    [InlineData("  11.222.333/0001-81\n", "11.222.333/0001-81")]
    [InlineData("11222333000181", "11.222.333/0001-81")]
    [InlineData("11 222 333 0001 81", "11.222.333/0001-81")]
    [InlineData("12abc34501de35", "12.ABC.345/01DE-35")]
    [InlineData("12.ABC.345/01DE-35", "12.ABC.345/01DE-35")]
    public void Format_AcceptsPastedTextInAnyFormatAndUppercases(string pasted, string expected)
    {
        Cnpj.Format(pasted).Should().Be(expected);
    }

    [Theory]
    [InlineData("1122233300018199999", "11.222.333/0001-81")]
    [InlineData("11.222.333/0001-8x", "11.222.333/0001-8")]
    [InlineData("11.222.333/0001-AB", "11.222.333/0001")]
    [InlineData("!@#$", "")]
    [InlineData("é1ç2", "12")]
    public void Format_DropsExtraAndInvalidCharacters(string typed, string expected)
    {
        Cnpj.Format(typed).Should().Be(expected);
    }

    [Fact]
    public void Format_IsIdempotent()
    {
        var once = Cnpj.Format("12abc34501de35");

        Cnpj.Format(once).Should().Be(once);
    }

    [Fact]
    public void Format_HandlesNull()
    {
        Cnpj.Format(null).Should().BeEmpty();
    }

    [Fact]
    public void Apply_PlacesCaretAtTheEndWhenTypingAtTheEnd()
    {
        var result = Cnpj.Apply("11.2", 4);

        result.Text.Should().Be("11.2");
        result.Caret.Should().Be(4);
    }

    [Fact]
    public void Apply_MovesCaretPastTheSeparatorItJustInserted()
    {
        var result = Cnpj.Apply("112", 3);

        result.Text.Should().Be("11.2");
        result.Caret.Should().Be(4);
    }

    [Fact]
    public void Apply_KeepsCaretInTheMiddleAfterInsertingThere()
    {
        var result = Cnpj.Apply("11.9222", 4);

        result.Text.Should().Be("11.922.2");
        result.Caret.Should().Be(4);
    }

    [Fact]
    public void Apply_PlacesCaretBeforeTheSeparatorWhenDeletingIt()
    {
        var result = Cnpj.Apply("11222", 2);

        result.Text.Should().Be("11.222");
        result.Caret.Should().Be(2);
    }

    [Fact]
    public void Apply_PlacesCaretAtStartWhenNothingPrecedesIt()
    {
        Cnpj.Apply("11.222", 0).Caret.Should().Be(0);
    }

    [Fact]
    public void Apply_ClampsInvalidCaret()
    {
        Cnpj.Apply("11222", 99).Caret.Should().Be(6);
        Cnpj.Apply("11222", -5).Caret.Should().Be(0);
    }

    [Theory]
    [InlineData("000.000.000-00", "12345678901", "123.456.789-01")]
    [InlineData("00000-000", "01310100", "01310-100")]
    [InlineData("(00) 00000-0000", "11987654321", "(11) 98765-4321")]
    [InlineData("00/00/0000", "31122026", "31/12/2026")]
    [InlineData("0000-00", "202611", "2026-11")]
    public void Format_WorksForOtherFixedFormats(string pattern, string typed, string expected)
    {
        new MaskPattern(pattern).Format(typed).Should().Be(expected);
    }

    [Fact]
    public void Format_LeadingLiteralAppearsOnlyWithContent()
    {
        var phone = new MaskPattern("(00) 00000-0000");

        phone.Format("").Should().BeEmpty();
        phone.Format("1").Should().Be("(1");
    }
}
