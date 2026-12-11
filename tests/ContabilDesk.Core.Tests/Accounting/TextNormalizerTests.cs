using AwesomeAssertions;
using ContabilDesk.Core.Accounting;

namespace ContabilDesk.Core.Tests.Accounting;

public class TextNormalizerTests
{
    [Theory]
    [InlineData("  Tarifa   Bancária  ", "TARIFA BANCARIA")]
    [InlineData("Conta de água – Pão", "CONTA DE AGUA – PAO")]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    public void Normalize_RemovesAccentsCaseAndExtraSpaces(string? input, string expected)
    {
        TextNormalizer.Normalize(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("PIX-ENVIADO/JOÃO  S.A.", "PIX ENVIADO JOAO S A")]
    [InlineData("DARF*1234", "DARF 1234")]
    public void Words_TurnsPunctuationIntoSpaces(string input, string expected)
    {
        TextNormalizer.Words(input).Should().Be(expected);
    }
}
