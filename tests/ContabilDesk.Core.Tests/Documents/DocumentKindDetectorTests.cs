using System.Text;
using AwesomeAssertions;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Tests.Documents;

public class DocumentKindDetectorTests
{
    private static DocumentDetection Detect(string fileName, string content) => Detect(fileName, Encoding.UTF8.GetBytes(content));

    private static DocumentDetection Detect(string fileName, byte[] content)
    {
        using var stream = new MemoryStream(content);
        return DocumentKindDetector.Detect(fileName, stream);
    }

    private static string Nfe(string model) =>
        $"""<?xml version="1.0" encoding="UTF-8"?><nfeProc xmlns="http://www.portalfiscal.inf.br/nfe"><NFe><infNFe Id="NFe1"><ide><cUF>35</cUF><mod>{model}</mod><serie>1</serie></ide></infNFe></NFe></nfeProc>""";

    [Theory]
    [InlineData("55", DocumentKind.NFe)]
    [InlineData("65", DocumentKind.NFCe)]
    public void Xml_NfeModelDecidesBetweenNFeAndNFCe(string model, DocumentKind expected)
    {
        var result = Detect("nota.xml", Nfe(model));

        result.Kind.Should().Be(expected);
        result.IsRecognized.Should().BeTrue();
        result.Message.Should().BeEmpty();
    }

    [Fact]
    public void Xml_UnsupportedNfeModelIsNotRecognizedAndSaysWhy()
    {
        var result = Detect("nota.xml", Nfe("57"));

        result.Kind.Should().Be(DocumentKind.Unknown);
        result.Message.Should().Contain("57");
    }

    [Fact]
    public void Xml_NfeWithoutNamespaceAndWithByteOrderMarkIsStillDetected()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("<NFe><infNFe><ide><mod>55</mod></ide></infNFe></NFe>")).ToArray();

        Detect("a.xml", bytes).Kind.Should().Be(DocumentKind.NFe);
    }

    [Theory]
    [InlineData("""<CompNfse xmlns="http://www.abrasf.org.br/nfse.xsd"><Nfse><InfNfse><Numero>1</Numero></InfNfse></Nfse></CompNfse>""")]
    [InlineData("""<NFSe xmlns="http://www.sped.fazenda.gov.br/nfse"><infNFSe><nNFSe>1</nNFSe></infNFSe></NFSe>""")]
    [InlineData("""<?xml version="1.0"?><ConsultarNfseResposta><ListaNfse><CompNfse/></ListaNfse></ConsultarNfseResposta>""")]
    public void Xml_ServiceInvoicesAreDetectedByElementName(string xml)
    {
        Detect("servico.xml", xml).Kind.Should().Be(DocumentKind.NFSe);
    }

    [Fact]
    public void Xml_ReadsOnlyTheStartOfBigDocuments()
    {
        var items = string.Concat(Enumerable.Repeat("<det><prod><xProd>x</xProd></prod></det>", 20000));
        var xml = $"<nfeProc><NFe><infNFe><ide><mod>55</mod></ide>{items}</infNFe></NFe></nfeProc>";

        Detect("grande.xml", xml).Kind.Should().Be(DocumentKind.NFe);
    }

    [Theory]
    [InlineData("<outra><coisa/></outra>")]
    [InlineData("<html><body>oi</body></html>")]
    public void Xml_UnrelatedXmlIsNotRecognized(string xml)
    {
        var result = Detect("qualquer.xml", xml);

        result.Kind.Should().Be(DocumentKind.Unknown);
        result.Message.Should().Be(DocumentKindDetector.UnknownMessage);
    }

    [Theory]
    [InlineData("<nfeProc><NFe><infNFe><ide><mod>55</ide>")]
    [InlineData("<a><b></a>")]
    public void Xml_BrokenXmlSaysItIsInvalid(string xml)
    {
        var result = Detect("quebrado.xml", xml);

        result.Kind.Should().Be(DocumentKind.Unknown);
        result.Message.Should().Be(DocumentKindDetector.InvalidXmlMessage);
    }

    [Fact]
    public void Xml_ExternalEntitiesAreNeverResolved()
    {
        const string xml = """<?xml version="1.0"?><!DOCTYPE a [<!ENTITY x SYSTEM "file:///etc/passwd">]><a>&x;</a>""";

        var result = Detect("ataque.xml", xml);

        result.Kind.Should().Be(DocumentKind.Unknown);
    }

    [Theory]
    [InlineData("OFXHEADER:100\nDATA:OFXSGML\nVERSION:102\n\n<OFX><SIGNONMSGSRSV1>")]
    [InlineData("""<?xml version="1.0"?><?OFX OFXHEADER="200" VERSION="211"?><OFX><SIGNONMSGSRSV1/></OFX>""")]
    public void Ofx_IsDetectedBySgmlHeaderOrXmlRoot(string content)
    {
        Detect("extrato.ofx", content).Kind.Should().Be(DocumentKind.Ofx);
    }

    [Theory]
    [InlineData("extrato_novembro.pdf", DocumentKind.PdfStatement)]
    [InlineData("EXTRATO-BB.PDF", DocumentKind.PdfStatement)]
    [InlineData("Holerite João.pdf", DocumentKind.PaySlip)]
    [InlineData("contracheque_11.pdf", DocumentKind.PaySlip)]
    [InlineData("recibo de pagamento de salário.pdf", DocumentKind.PaySlip)]
    [InlineData("scan0001.pdf", DocumentKind.Pdf)]
    public void Pdf_IsClassifiedByNameAndAlwaysAsksForConference(string fileName, DocumentKind expected)
    {
        var result = Detect(fileName, "%PDF-1.7\n1 0 obj\n");

        result.Kind.Should().Be(expected);
        result.IsRecognized.Should().BeTrue();
        result.Message.Should().Be(DocumentKindDetector.PdfMessage);
    }

    private static byte[] ZipHeader() => [0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x00, 0x00];

    [Theory]
    [InlineData("LANCAMENTOS_FOLHA.xlsx")]
    [InlineData("folha-11-2026.xlsm")]
    [InlineData("Lançamentos Folha.xlsx")]
    public void Spreadsheet_PayrollIsDetectedByName(string fileName)
    {
        Detect(fileName, ZipHeader()).Kind.Should().Be(DocumentKind.Payroll);
    }

    [Theory]
    [InlineData("planilha.xlsx")]
    [InlineData("folha.zip")]
    [InlineData("backup.docx")]
    public void Zip_OtherPackagesAreNotRecognized(string fileName)
    {
        Detect(fileName, ZipHeader()).Kind.Should().Be(DocumentKind.Unknown);
    }

    [Fact]
    public void EmptyFile_IsNotRecognizedAndSaysItIsEmpty()
    {
        var result = Detect("vazio.xml", []);

        result.Kind.Should().Be(DocumentKind.Unknown);
        result.Message.Should().Be(DocumentKindDetector.EmptyMessage);
    }

    [Theory]
    [InlineData("texto qualquer sem formato")]
    [InlineData("a;b;c\n1;2;3")]
    public void PlainText_IsNotRecognized(string content)
    {
        Detect("dados.csv", content).Kind.Should().Be(DocumentKind.Unknown);
    }

    [Fact]
    public void BinaryGarbage_IsNotRecognized()
    {
        Detect("lixo.bin", [0x00, 0xFF, 0x10, 0x80, 0x7F, 0x01]).Kind.Should().Be(DocumentKind.Unknown);
    }

    [Fact]
    public void ContentWinsOverTheExtension()
    {
        Detect("nota.pdf", Nfe("55")).Kind.Should().Be(DocumentKind.NFe);
        Detect("nota.xml", "%PDF-1.4").Kind.Should().Be(DocumentKind.Pdf);
    }
}
