using System.Text;
using AwesomeAssertions;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Accounting;

public class OfxReaderTests
{
    private static StatementReadResult Read(string text, Encoding? encoding = null)
    {
        using var stream = new MemoryStream((encoding ?? new UTF8Encoding(false)).GetBytes(text));
        return OfxReader.Read(stream);
    }

    [Fact]
    public void Sgml_ReadsDateAmountSignDescriptionAndIdentifier()
    {
        var result = Read(InvoiceSamples.Ofx(("20261105", "-150.50", "ABC1", "TARIFA BANCARIA"), ("20261110", "2500.00", "ABC2", "PIX RECEBIDO JOAO")));

        result.IsRead.Should().BeTrue();
        result.Entries.Should().HaveCount(2);
        result.Entries[0].Should().Be(new ParsedStatementEntry(new DateTime(2026, 11, 5), "TARIFA BANCARIA", 150.50m, StatementEntryKind.Debit, "ABC1", false));
        result.Entries[1].Kind.Should().Be(StatementEntryKind.Credit);
        result.Entries[1].Amount.Should().Be(2500m);
    }

    [Fact]
    public void Xml_Version2WithClosingTagsIsAlsoRead()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?><?OFX OFXHEADER="200" VERSION="211"?>
            <OFX><BANKMSGSRSV1><STMTTRNRS><STMTRS><BANKTRANLIST>
            <STMTTRN><TRNTYPE>DEBIT</TRNTYPE><DTPOSTED>20261103000000[-3:BRT]</DTPOSTED><TRNAMT>-45.90</TRNAMT><FITID>X1</FITID><NAME>PAGTO</NAME><MEMO>ENERGIA ELETRICA</MEMO></STMTTRN>
            <STMTTRN><TRNTYPE>CREDIT</TRNTYPE><DTPOSTED>20261104</DTPOSTED><TRNAMT>10.00</TRNAMT><FITID>X2</FITID><MEMO>DEPOSITO</MEMO></STMTTRN>
            </BANKTRANLIST></STMTRS></STMTTRNRS></BANKMSGSRSV1></OFX>
            """;

        var result = Read(xml);

        result.Entries.Select(entry => entry.Description).Should().Equal("PAGTO - ENERGIA ELETRICA", "DEPOSITO");
        result.Entries.Select(entry => entry.Amount).Should().Equal(45.90m, 10m);
    }

    [Fact]
    public void Latin1Accents_AreDecodedWhenTheFileIsNotUtf8()
    {
        var result = Read(InvoiceSamples.Ofx(("20261105", "-10.00", "A", "PAGAMENTO CONCESSIONÁRIA")), Encoding.Latin1);

        result.Entries.Single().Description.Should().Be("PAGAMENTO CONCESSIONÁRIA");
    }

    [Fact]
    public void Utf8WithByteOrderMark_IsRead()
    {
        var result = Read("﻿" + InvoiceSamples.Ofx(("20261105", "-10.00", "A", "AÇÃO")));

        result.Entries.Single().Description.Should().Be("AÇÃO");
    }

    [Theory]
    [InlineData("-150,50")]
    [InlineData("1.234,56")]
    [InlineData("abc")]
    public void AmountsOutsideTheInvariantFormat_AreRejectedInsteadOfGuessed(string amount)
    {
        var result = Read(InvoiceSamples.Ofx(("20261105", amount, "A", "X")));

        result.IsRead.Should().BeFalse();
        result.Error.Should().Contain("Valor inválido").And.Contain(amount);
    }

    [Theory]
    [InlineData("20261345")]
    [InlineData("2026")]
    [InlineData("ontem")]
    public void InvalidDates_AreRejected(string date)
    {
        Read(InvoiceSamples.Ofx((date, "-1.00", "A", "X"))).Error.Should().Contain("Data inválida");
    }

    [Fact]
    public void FileWithoutTransactions_IsRejected()
    {
        Read("OFXHEADER:100\n<OFX><BANKTRANLIST></BANKTRANLIST></OFX>").Error.Should().Be(OfxReader.EmptyMessage);
        Read("qualquer coisa").Error.Should().Be(OfxReader.EmptyMessage);
    }

    [Fact]
    public void VeryBigFile_IsRejectedBeforeBeingRead()
    {
        using var stream = new MemoryStream(new byte[OfxReader.MaxSize + 1]);

        OfxReader.Read(stream).Error.Should().Be(OfxReader.TooBigMessage);
    }

    [Fact]
    public void MissingIdentifierAndMemo_AreAllowed()
    {
        var result = Read("<OFX><STMTTRN><DTPOSTED>20261105<TRNAMT>-5.00</STMTTRN></OFX>");

        var entry = result.Entries.Should().ContainSingle().Subject;
        entry.ExternalId.Should().BeEmpty();
        entry.Description.Should().BeEmpty();
    }

    [Fact]
    public void ZeroAmount_IsTreatedAsCredit()
    {
        Read(InvoiceSamples.Ofx(("20261105", "0.00", "A", "AJUSTE"))).Entries.Single().Kind.Should().Be(StatementEntryKind.Credit);
    }
}
