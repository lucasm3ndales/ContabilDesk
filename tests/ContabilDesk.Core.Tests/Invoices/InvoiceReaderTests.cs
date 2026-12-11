using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Invoices;

public class InvoiceReaderTests
{
    private static InvoiceReadResult Read(string xml, DocumentKind kind)
    {
        using var stream = InvoiceSamples.Stream(xml);
        return InvoiceReader.Read(stream, kind);
    }

    [Fact]
    public void Nfe_ReadsHeaderPartiesTotalsAndItems()
    {
        var result = Read(InvoiceSamples.Nfe(number: 7, series: "2"), DocumentKind.NFe);

        result.IsRead.Should().BeTrue();
        var invoice = result.Invoice!;
        invoice.Kind.Should().Be(DocumentKind.NFe);
        invoice.AccessKey.Should().Be(InvoiceSamples.AccessKey(7)).And.HaveLength(44);
        invoice.Number.Should().Be("7");
        invoice.Series.Should().Be("2");
        invoice.IssuedAt.Should().Be(new DateTime(2026, 11, 10, 10, 30, 0));
        invoice.IssuerCnpj.Should().Be(InvoiceSamples.CompanyCnpj);
        invoice.IssuerName.Should().Be("Emitente Ltda");
        invoice.RecipientCnpj.Should().Be(InvoiceSamples.OtherCnpj);
        invoice.RecipientName.Should().Be("Destinatario Ltda");
        (invoice.TotalAmount, invoice.Icms, invoice.Pis, invoice.Cofins).Should().Be((150.00m, 18.00m, 0.98m, 4.50m));
        invoice.Iss.Should().Be(0);
        invoice.IsIssRetained.Should().BeFalse();
        invoice.Items.Should().HaveCount(2);
        invoice.Items[0].Should().Be(new ParsedInvoiceItem(1, "Pao frances", 10m, 5m, 50m, "19059090", "5102"));
        invoice.Items[1].Description.Should().Be("Bolo");
    }

    [Fact]
    public void Nfce_UsesTheKindGivenByTheCaller()
    {
        var result = Read(InvoiceSamples.Nfe(model: "65"), DocumentKind.NFCe);

        result.Invoice!.Kind.Should().Be(DocumentKind.NFCe);
    }

    [Fact]
    public void Nfe_KeepsTheWallClockTimeOfTheIssuerWhateverTheOffset()
    {
        Read(InvoiceSamples.Nfe(issuedAt: "2026-11-30T23:50:00-03:00"), DocumentKind.NFe).Invoice!.IssuedAt
            .Should().Be(new DateTime(2026, 11, 30, 23, 50, 0));
        Read(InvoiceSamples.Nfe(issuedAt: "2026-12-01T00:10:00+09:00"), DocumentKind.NFe).Invoice!.IssuedAt
            .Should().Be(new DateTime(2026, 12, 1, 0, 10, 0));
    }

    [Fact]
    public void Nfe_FallsBackToTheProtocolKeyWhenTheIdIsMissing()
    {
        var xml = InvoiceSamples.Nfe(number: 3).Replace($"Id=\"NFe{InvoiceSamples.AccessKey(3)}\"", string.Empty, StringComparison.Ordinal);

        Read(xml, DocumentKind.NFe).Invoice!.AccessKey.Should().Be(InvoiceSamples.AccessKey(3));
    }

    [Theory]
    [InlineData("123")]
    [InlineData("")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZABCDEFGHIJKLMNOPQR")]
    public void Nfe_WithoutAValidKeyIsRejected(string key)
    {
        var xml = InvoiceSamples.Nfe(accessKey: key).Replace($"<chNFe>{key}</chNFe>", string.Empty, StringComparison.Ordinal);

        Read(xml, DocumentKind.NFe).Error.Should().Be(InvoiceReader.MissingKeyMessage);
    }

    [Fact]
    public void Nfe_RecipientWithCpfIsNotStoredNorItsName()
    {
        var invoice = Read(InvoiceSamples.Nfe(recipientDocument: "CPF"), DocumentKind.NFCe).Invoice!;

        invoice.RecipientCnpj.Should().BeEmpty();
        invoice.RecipientName.Should().BeEmpty();
    }

    [Fact]
    public void Nfe_AlphanumericCnpjIsNormalized()
    {
        var invoice = Read(InvoiceSamples.Nfe(recipientCnpj: "12abc34501de35"), DocumentKind.NFe).Invoice!;

        invoice.RecipientCnpj.Should().Be("12ABC34501DE35");
    }

    [Fact]
    public void Nfe_ReadsIbsAndCbsFromTheTaxReformTotals()
    {
        var extra = "<IBSCBSTot><gIBS><vIBS>12.34</vIBS></gIBS><gCBS><vCBS>5.67</vCBS></gCBS></IBSCBSTot>";

        var invoice = Read(InvoiceSamples.Nfe(extra: extra), DocumentKind.NFe).Invoice!;

        (invoice.Ibs, invoice.Cbs).Should().Be((12.34m, 5.67m));
    }

    [Fact]
    public void Nfe_MissingTotalIsRejectedAndSaysWhichField()
    {
        var xml = InvoiceSamples.Nfe().Replace("<vNF>150.00</vNF>", string.Empty, StringComparison.Ordinal);

        Read(xml, DocumentKind.NFe).Error.Should().Contain("vNF");
    }

    [Theory]
    [InlineData("150,00")]
    [InlineData("1.234,56")]
    [InlineData("abc")]
    public void Nfe_AmountsThatAreNotInvariantDecimalsAreRejectedInsteadOfGuessed(string total)
    {
        var result = Read(InvoiceSamples.Nfe(total: total), DocumentKind.NFe);

        result.IsRead.Should().BeFalse();
        result.Error.Should().Contain("vNF").And.Contain(total);
    }

    [Fact]
    public void Nfe_InvalidOptionalTaxIsAlsoRejected()
    {
        var xml = InvoiceSamples.Nfe().Replace("<vICMS>18.00</vICMS>", "<vICMS>18,00</vICMS>", StringComparison.Ordinal);

        Read(xml, DocumentKind.NFe).Error.Should().Contain("vICMS");
    }

    [Fact]
    public void Nfe_InvalidDateIsRejected()
    {
        Read(InvoiceSamples.Nfe(issuedAt: "ontem"), DocumentKind.NFe).Error.Should().Contain("data de emissão");
    }

    [Theory]
    [InlineData("<nfeProc><NFe><infNFe")]
    [InlineData("não é xml")]
    [InlineData("")]
    public void BrokenXmlIsRejected(string xml)
    {
        Read(xml, DocumentKind.NFe).Error.Should().Be(InvoiceReader.InvalidXmlMessage);
    }

    [Fact]
    public void XmlWithoutTheInvoiceElementIsRejected()
    {
        Read("<outra><coisa/></outra>", DocumentKind.NFe).Error.Should().Be(InvoiceReader.InvalidXmlMessage);
        Read("<outra><coisa/></outra>", DocumentKind.NFSe).Error.Should().Be(InvoiceReader.InvalidXmlMessage);
    }

    [Fact]
    public void ExternalEntitiesAreNeverResolved()
    {
        const string xml = """<?xml version="1.0"?><!DOCTYPE a [<!ENTITY x SYSTEM "file:///etc/passwd">]><infNFe>&x;</infNFe>""";

        Read(xml, DocumentKind.NFe).IsRead.Should().BeFalse();
    }

    [Fact]
    public void VeryBigXmlIsRejectedBeforeBeingLoaded()
    {
        using var stream = new MemoryStream(new byte[InvoiceReader.MaxXmlSize + 1]);

        InvoiceReader.Read(stream, DocumentKind.NFe).Error.Should().Be(InvoiceReader.TooBigMessage);
    }

    [Fact]
    public void UnsupportedKindIsRejected()
    {
        Read(InvoiceSamples.Nfe(), DocumentKind.Ofx).Error.Should().Be(InvoiceReader.UnsupportedMessage);
    }

    [Fact]
    public void NfseAbrasf_ReadsPartiesValuesAndBuildsAStableKey()
    {
        var invoice = Read(InvoiceSamples.NfseAbrasf(number: 15), DocumentKind.NFSe).Invoice!;

        invoice.Kind.Should().Be(DocumentKind.NFSe);
        invoice.AccessKey.Should().Be($"NFSE-4314902-{InvoiceSamples.CompanyCnpj}-15");
        invoice.Number.Should().Be("15");
        invoice.IssuedAt.Should().Be(new DateTime(2026, 11, 12, 9, 0, 0));
        invoice.IssuerCnpj.Should().Be(InvoiceSamples.CompanyCnpj);
        invoice.IssuerName.Should().Be("Prestador Ltda");
        invoice.RecipientCnpj.Should().Be(InvoiceSamples.OtherCnpj);
        invoice.RecipientName.Should().Be("Tomador Ltda");
        (invoice.TotalAmount, invoice.Iss).Should().Be((1000m, 50m));
        invoice.IsIssRetained.Should().BeFalse();
        invoice.Items.Should().ContainSingle().Which.Description.Should().Be("Consultoria contabil");
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("2", false)]
    public void NfseAbrasf_RetainedIssFollowsTheIssRetidoFlag(string flag, bool expected)
    {
        Read(InvoiceSamples.NfseAbrasf(retained: flag), DocumentKind.NFSe).Invoice!.IsIssRetained.Should().Be(expected);
    }

    [Fact]
    public void NfseAbrasf_CommaDecimalIsRejectedInsteadOfBecomingAHundredTimesBigger()
    {
        var result = Read(InvoiceSamples.NfseAbrasf(valueSeparator: ","), DocumentKind.NFSe);

        result.IsRead.Should().BeFalse();
        result.Error.Should().Contain("ValorServicos");
    }

    [Fact]
    public void NfseAbrasf_WithoutNumberOrIssuerIsRejected()
    {
        var xml = InvoiceSamples.NfseAbrasf().Replace("<Numero>1</Numero>", string.Empty, StringComparison.Ordinal);

        Read(xml, DocumentKind.NFSe).Error.Should().Be(InvoiceReader.MissingKeyMessage);
    }

    [Fact]
    public void NfseNational_ReadsTheFieldsAndUsesTheFiftyDigitIdAsKey()
    {
        var invoice = Read(InvoiceSamples.NfseNational(number: 21), DocumentKind.NFSe).Invoice!;

        invoice.AccessKey.Should().HaveLength(50).And.MatchRegex("^[0-9]+$");
        invoice.Number.Should().Be("21");
        invoice.Series.Should().Be("900");
        invoice.IssuedAt.Should().Be(new DateTime(2026, 11, 15, 14, 0, 0));
        invoice.IssuerName.Should().Be("Prestador Nacional Ltda");
        invoice.RecipientName.Should().Be("Tomador Nacional Ltda");
        (invoice.TotalAmount, invoice.Iss).Should().Be((2000m, 100m));
        invoice.IsIssRetained.Should().BeFalse();
    }

    [Theory]
    [InlineData("1", false)]
    [InlineData("2", true)]
    [InlineData("3", true)]
    public void NfseNational_RetentionTypeTwoOrThreeMeansRetainedIss(string type, bool expected)
    {
        Read(InvoiceSamples.NfseNational(retention: type), DocumentKind.NFSe).Invoice!.IsIssRetained.Should().Be(expected);
    }

    [Fact]
    public void NfseNational_WithoutTheFiftyDigitIdIsRejected()
    {
        var xml = InvoiceSamples.NfseNational().Replace("Id=\"NFS", "Id=\"X", StringComparison.Ordinal);

        Read(xml, DocumentKind.NFSe).Error.Should().Be(InvoiceReader.MissingKeyMessage);
    }
}
