using AwesomeAssertions;
using ContabilDesk.Core.Validation;

namespace ContabilDesk.Core.Tests.Validation;

public class CnpjTests
{
    [Theory]
    [InlineData("11.222.333/0001-81")]
    [InlineData("11222333000181")]
    [InlineData("  11.222.333/0001-81  ")]
    public void IsValid_AcceptsNumericCnpj(string value)
    {
        Cnpj.IsValid(value).Should().BeTrue();
    }

    [Theory]
    [InlineData("12.ABC.345/01DE-35")]
    [InlineData("12abc34501de35")]
    public void IsValid_AcceptsAlphanumericCnpj(string value)
    {
        Cnpj.IsValid(value).Should().BeTrue();
    }

    [Theory]
    [InlineData("11.222.333/0001-82")]
    [InlineData("12.ABC.345/01DE-36")]
    [InlineData("12.ABC.345/01DE-3A")]
    public void IsValid_RejectsWrongCheckDigits(string value)
    {
        Cnpj.IsValid(value).Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1122233300018")]
    [InlineData("112223330001811")]
    public void IsValid_RejectsWrongLengthOrEmpty(string? value)
    {
        Cnpj.IsValid(value).Should().BeFalse();
    }

    [Theory]
    [InlineData("00000000000000")]
    [InlineData("11111111111111")]
    [InlineData("AAAAAAAAAAAA00")]
    public void IsValid_RejectsRepeatedCharacters(string value)
    {
        Cnpj.IsValid(value).Should().BeFalse();
    }

    [Fact]
    public void Normalize_KeepsOnlyUppercaseLettersAndDigits()
    {
        Cnpj.Normalize(" 12.abc.345/01de-35 ").Should().Be("12ABC34501DE35");
    }

    [Fact]
    public void Normalize_ReturnsEmptyWhenNull()
    {
        Cnpj.Normalize(null).Should().BeEmpty();
    }

    [Fact]
    public void Format_AppliesMask()
    {
        Cnpj.Format("11222333000181").Should().Be("11.222.333/0001-81");
        Cnpj.Format("12abc34501de35").Should().Be("12.ABC.345/01DE-35");
    }

    [Fact]
    public void Format_KeepsIncompleteValue()
    {
        Cnpj.Format("1122").Should().Be("1122");
    }
}
