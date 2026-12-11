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
        var result = Read("09/11/26 DEPOSITO EM CONTA 500,00", "10/11/26 PAGTO FORNECEDOR 200,00", "11/11/26 MOVIMENTO QUALQUER 10,00");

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
    public void ImpossibleDatesAreSkipped()
    {
        var result = Read("31/02/2026 PIX RECEBIDO X 10,00 C", "15/13/2026 PIX RECEBIDO Y 10,00 C", "15/11/2026 PIX RECEBIDO Z 10,00 C");

        result.Entries.Should().ContainSingle().Which.Description.Should().Be("PIX RECEBIDO Z");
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
