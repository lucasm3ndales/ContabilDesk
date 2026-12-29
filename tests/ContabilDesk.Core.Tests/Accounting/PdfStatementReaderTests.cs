using AwesomeAssertions;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace ContabilDesk.Core.Tests.Accounting;

public class PdfStatementReaderTests
{
    private static MemoryStream Pdf(params string[] lines)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        var y = 780.0;

        foreach (var line in lines)
        {
            page.AddText(line, 10, new PdfPoint(40, y), font);
            y -= 16;
        }

        return new MemoryStream(builder.Build());
    }

    private static StatementReadResult Read(params string[] lines)
    {
        using var stream = Pdf(lines);
        return PdfStatementReader.Read(stream, 2026);
    }

    [Fact]
    public void ExplicitCreditAndDebitMarkers_AreCertain()
    {
        var result = Read("05/11/2026 PIX RECEBIDO JOAO 1.250,00 C", "06/11/2026 PAGAMENTO BOLETO 300,50 D");

        result.IsRead.Should().BeTrue();
        result.Entries.Should().HaveCount(2);
        result.Entries[0].Should().Be(new ParsedStatementEntry(new DateTime(2026, 11, 5), "PIX RECEBIDO JOAO", 1250m, StatementEntryKind.Credit, string.Empty, false));
        result.Entries[1].Should().Be(new ParsedStatementEntry(new DateTime(2026, 11, 6), "PAGAMENTO BOLETO", 300.50m, StatementEntryKind.Debit, string.Empty, false));
    }

    [Fact]
    public void NegativeAmounts_AreDebitsWithoutDoubt()
    {
        var result = Read("07/11 TARIFA MENSAL -29,90", "08/11 SAQUE 100,00-");

        result.Entries.Should().OnlyContain(entry => entry.Kind == StatementEntryKind.Debit && !entry.IsUncertain);
        result.Entries.Select(entry => entry.Date).Should().Equal(new DateTime(2026, 11, 7), new DateTime(2026, 11, 8));
    }

    [Fact]
    public void WithoutMarker_TheSignIsDeducedFromTheHistoryAndMarkedUncertain()
    {
        var result = Read("09/11/2026 DEPOSITO EM CONTA 500,00", "10/11 PAGTO FORNECEDOR 200,00", "11/11/2026 MOVIMENTO QUALQUER 10,00");

        result.Entries.Select(entry => (entry.Kind, entry.IsUncertain)).Should().Equal(
            (StatementEntryKind.Credit, true),
            (StatementEntryKind.Debit, true),
            (StatementEntryKind.Debit, true));
        result.Entries[0].Date.Should().Be(new DateTime(2026, 11, 9));
    }

    [Fact]
    public void SecondAmountOnTheLine_IsTheBalanceAndIsIgnored()
    {
        var result = Read("12/11/2026 PIX RECEBIDO MARIA 100,00 C 1.600,00 C");

        var entry = result.Entries.Should().ContainSingle().Subject;
        entry.Amount.Should().Be(100m);
        entry.Description.Should().Be("PIX RECEBIDO MARIA");
    }

    [Fact]
    public void BalanceLinesAndTextWithoutDatesAreIgnored()
    {
        var result = Read("EXTRATO DE CONTA CORRENTE", "01/11/2026 SALDO ANTERIOR 1.000,00 C", "02/11/2026 PIX RECEBIDO ANA 50,00 C", "Pagina 1 de 1");

        result.Entries.Should().ContainSingle().Which.Description.Should().Be("PIX RECEBIDO ANA");
    }

    [Fact]
    public void YearWithTwoDigits_IsNotADate()
    {
        var result = Read("09/11/26 PIX RECEBIDO X 10,00 C", "10/11/2026 PIX RECEBIDO Y 10,00 C");

        result.Entries.Should().ContainSingle().Which.Description.Should().Be("PIX RECEBIDO Y");
    }

    [Fact]
    public void ImpossibleDatesAreSkipped()
    {
        var result = Read("31/02/2026 PIX RECEBIDO X 10,00 C", "15/13/2026 PIX RECEBIDO Y 10,00 C", "15/11/2026 PIX RECEBIDO Z 10,00 C");

        result.Entries.Should().ContainSingle().Which.Description.Should().Be("PIX RECEBIDO Z");
    }

    private static readonly string[] DayOnlyStatement =
    [
        "BANCO EXEMPLO",
        "SALDO DISPONIVEL...........R$          3.000,00",
        "SALDO ANT EM 29/10/2026                  1.000,00",
        "++  MOVIMENTOS NOV/2026",
        "05  DEP DIN CX AG       000111           500,00",
        "PIX RECEBIDO        AB12CD           800,00",
        "NOME: MARIA FICTICIA DA SILVA",
        "ABERT.CADASTRO      000222            60,00-",
        "SALDO NA DATA                      2.240,00",
        "06  ESTORNO TARIFA      000333            60,00",
        "PIX                 000444           300,00-",
        "NOME: MUNICIPIO EXEMPLO",
        "SALDO NA DATA                      2.000,00",
        "----- EXTRATO EMITIDO AS 10:00 DE 30/11/2026 -----"
    ];

    [Fact]
    public void DayOnlyLayout_TakesTheMonthFromTheHeaderAndAppendsTheNameLine()
    {
        var result = Read(DayOnlyStatement);

        result.IsRead.Should().BeTrue();
        result.Entries.Select(entry => (entry.Date, entry.Description, entry.Amount, entry.Kind)).Should().Equal(
            (new DateTime(2026, 11, 5), "DEP DIN CX AG 000111", 500m, StatementEntryKind.Credit),
            (new DateTime(2026, 11, 5), "PIX RECEBIDO AB12CD MARIA FICTICIA DA SILVA", 800m, StatementEntryKind.Credit),
            (new DateTime(2026, 11, 5), "ABERT.CADASTRO 000222", 60m, StatementEntryKind.Debit),
            (new DateTime(2026, 11, 6), "ESTORNO TARIFA 000333", 60m, StatementEntryKind.Credit),
            (new DateTime(2026, 11, 6), "PIX 000444 MUNICIPIO EXEMPLO", 300m, StatementEntryKind.Debit));
    }

    [Fact]
    public void DayOnlyLayout_DoesNotTurnBalanceLinesIntoMovements()
    {
        Read(DayOnlyStatement).Entries.Should().NotContain(entry => entry.Description.Contains("SALDO", StringComparison.Ordinal));
    }

    [Fact]
    public void DayOnlyLayout_WhenTheDayBalancesMatch_NoEntryIsUncertain()
    {
        Read(DayOnlyStatement).Entries.Should().OnlyContain(entry => !entry.IsUncertain);
    }

    [Fact]
    public void DayOnlyLayout_WhenTheDayBalanceDoesNotMatch_UnsignedEntriesStayUncertain()
    {
        var lines = DayOnlyStatement.Select(line => line.Replace("2.240,00", "2.241,00", StringComparison.Ordinal)).ToArray();

        var result = Read(lines);

        result.Entries.Where(entry => entry.IsUncertain).Select(entry => entry.Description).Should().Equal("DEP DIN CX AG 000111", "PIX RECEBIDO AB12CD MARIA FICTICIA DA SILVA", "ESTORNO TARIFA 000333");
    }

    [Fact]
    public void DayOnlyLayout_WithoutBalances_UnsignedEntriesAreCreditsWhenDebitsCarryASign()
    {
        var lines = DayOnlyStatement.Where(line => !line.StartsWith("SALDO", StringComparison.Ordinal)).ToArray();

        var result = Read(lines);

        result.Entries.Where(entry => entry.IsUncertain).Select(entry => entry.Kind).Should().Equal(StatementEntryKind.Credit, StatementEntryKind.Credit, StatementEntryKind.Credit);
        result.Entries.Where(entry => !entry.IsUncertain).Select(entry => entry.Kind).Should().Equal(StatementEntryKind.Debit, StatementEntryKind.Debit);
    }

    [Fact]
    public void DayOnlyLayout_TextBeforeTheMonthHeaderIsNotAMovement()
    {
        var result = Read("SALDO DISPONIVEL...........R$          3.000,00", "TOTAL................R$          3.000,00", "++  MOVIMENTOS DEZ/2026", "02  PIX RECEBIDO        XY99ZZ           10,00");

        result.Entries.Should().ContainSingle().Which.Date.Should().Be(new DateTime(2026, 12, 2));
    }

    [Fact]
    public void ANameLineWithoutAMovementBeforeIt_IsIgnored()
    {
        var result = Read("++  MOVIMENTOS NOV/2026", "NOME: ALGUEM", "03  PIX RECEBIDO        AA11BB           10,00");

        result.Entries.Should().ContainSingle().Which.Description.Should().Be("PIX RECEBIDO AA11BB");
    }

    [Fact]
    public void ReversalOfAFee_IsACreditEvenWhenTheDirectionIsDeduced()
    {
        var result = Read("09/11/2026 ESTORNO TARIFA 60,00");

        result.Entries.Should().ContainSingle().Which.Kind.Should().Be(StatementEntryKind.Credit);
    }

    [Fact]
    public void PdfWithoutAnyRecognizedMovement_IsRejected()
    {
        Read("Relatorio qualquer", "sem movimentos").Error.Should().Be(PdfStatementReader.NoEntriesMessage);
    }

    [Fact]
    public void PdfWithoutText_IsReportedAsScanned()
    {
        var builder = new PdfDocumentBuilder();
        builder.AddPage(PageSize.A4);
        using var stream = new MemoryStream(builder.Build());

        PdfStatementReader.Read(stream, 2026).Error.Should().Be(PdfStatementReader.NoTextMessage);
    }

    [Theory]
    [InlineData("isto não é um pdf")]
    [InlineData("%PDF-1.4 quebrado")]
    public void BrokenPdf_IsRejectedWithoutThrowing(string content)
    {
        using var stream = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(content));

        PdfStatementReader.Read(stream, 2026).Error.Should().Be(PdfStatementReader.InvalidMessage);
    }

    [Fact]
    public void VeryBigPdf_IsRejected()
    {
        using var stream = new MemoryStream(new byte[PdfStatementReader.MaxSize + 1]);

        PdfStatementReader.Read(stream, 2026).Error.Should().Be(PdfStatementReader.TooBigMessage);
    }
}
