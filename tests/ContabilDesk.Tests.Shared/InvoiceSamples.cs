using System.Globalization;
using System.Text;

namespace ContabilDesk.Tests.Shared;

public static class InvoiceSamples
{
    public const string CompanyCnpj = "11222333000181";
    public const string OtherCnpj = "45997418000153";

    public static string AccessKey(int number, string model = "55") => $"3511{CompanyCnpj}{model}001{number:000000000}1{number:00000000}".PadRight(44, '0')[..44];

    public static string Nfe(
        int number = 1,
        string issuerCnpj = CompanyCnpj,
        string recipientCnpj = OtherCnpj,
        string issuedAt = "2026-11-10T10:30:00-03:00",
        string total = "150.00",
        string model = "55",
        string series = "1",
        string? accessKey = null,
        string recipientDocument = "CNPJ",
        string extra = "")
    {
        var key = accessKey ?? AccessKey(number, model);
        var recipientTag = recipientDocument == "CNPJ" ? $"<CNPJ>{recipientCnpj}</CNPJ>" : $"<CPF>12345678909</CPF>";

        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <nfeProc xmlns="http://www.portalfiscal.inf.br/nfe" versao="4.00">
              <NFe>
                <infNFe Id="NFe{key}" versao="4.00">
                  <ide><cUF>43</cUF><mod>{model}</mod><serie>{series}</serie><nNF>{number}</nNF><dhEmi>{issuedAt}</dhEmi></ide>
                  <emit><CNPJ>{issuerCnpj}</CNPJ><xNome>Emitente Ltda</xNome></emit>
                  <dest>{recipientTag}<xNome>Destinatario Ltda</xNome></dest>
                  <det nItem="1"><prod><cProd>1</cProd><xProd>Pao frances</xProd><NCM>19059090</NCM><CFOP>5102</CFOP><qCom>10.0000</qCom><vUnCom>5.0000000000</vUnCom><vProd>50.00</vProd></prod></det>
                  <det nItem="2"><prod><cProd>2</cProd><xProd>Bolo</xProd><NCM>19059090</NCM><CFOP>5102</CFOP><qCom>2.0000</qCom><vUnCom>50.0000000000</vUnCom><vProd>100.00</vProd></prod></det>
                  <total><ICMSTot><vICMS>18.00</vICMS><vPIS>0.98</vPIS><vCOFINS>4.50</vCOFINS><vNF>{total}</vNF></ICMSTot>{extra}</total>
                </infNFe>
              </NFe>
              <protNFe><infProt><chNFe>{key}</chNFe></infProt></protNFe>
            </nfeProc>
            """;
    }

    public static string NfseAbrasf(
        int number = 1,
        string issuerCnpj = CompanyCnpj,
        string takerCnpj = OtherCnpj,
        string issuedAt = "2026-11-12T09:00:00",
        string total = "1000.00",
        string iss = "50.00",
        string retained = "2",
        string valueSeparator = ".")
    {
        var totalText = total.Replace(".", valueSeparator, StringComparison.Ordinal);

        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <CompNfse xmlns="http://www.abrasf.org.br/nfse.xsd">
              <Nfse>
                <InfNfse>
                  <Numero>{number}</Numero>
                  <CodigoVerificacao>ABC123</CodigoVerificacao>
                  <DataEmissao>{issuedAt}</DataEmissao>
                  <PrestadorServico><IdentificacaoPrestador><Cnpj>{issuerCnpj}</Cnpj></IdentificacaoPrestador><RazaoSocial>Prestador Ltda</RazaoSocial></PrestadorServico>
                  <TomadorServico><IdentificacaoTomador><CpfCnpj><Cnpj>{takerCnpj}</Cnpj></CpfCnpj></IdentificacaoTomador><RazaoSocial>Tomador Ltda</RazaoSocial></TomadorServico>
                  <Servico>
                    <Valores><ValorServicos>{totalText}</ValorServicos><ValorIss>{iss}</ValorIss><IssRetido>{retained}</IssRetido></Valores>
                    <Discriminacao>Consultoria contabil</Discriminacao>
                    <CodigoMunicipio>4314902</CodigoMunicipio>
                  </Servico>
                </InfNfse>
              </Nfse>
            </CompNfse>
            """;
    }

    public static string NfseNational(
        long number = 1,
        string issuerCnpj = CompanyCnpj,
        string takerCnpj = OtherCnpj,
        string issuedAt = "2026-11-15T14:00:00-03:00",
        string total = "2000.00",
        string iss = "100.00",
        string retention = "1")
    {
        var key = $"4314902{number:0000000000000}".PadRight(50, '0')[..50];

        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <NFSe xmlns="http://www.sped.fazenda.gov.br/nfse" versao="1.00">
              <infNFSe Id="NFS{key}">
                <nNFSe>{number}</nNFSe>
                <emit><CNPJ>{issuerCnpj}</CNPJ><xNome>Prestador Nacional Ltda</xNome></emit>
                <valores><vISSQN>{iss}</vISSQN><vLiq>{total}</vLiq></valores>
                <DPS>
                  <infDPS>
                    <serie>900</serie>
                    <dhEmi>{issuedAt}</dhEmi>
                    <toma><CNPJ>{takerCnpj}</CNPJ><xNome>Tomador Nacional Ltda</xNome></toma>
                    <serv><cServ><xDescServ>Servico de teste</xDescServ></cServ></serv>
                    <valores><vServPrest><vServ>{total}</vServ></vServPrest><trib><tribMun><tpRetISSQN>{retention}</tpRetISSQN></tribMun></trib></valores>
                  </infDPS>
                </DPS>
              </infNFSe>
            </NFSe>
            """;
    }

    public static string Ofx(params (string Date, string Amount, string Id, string Memo)[] entries)
    {
        var body = string.Concat(entries.Select(entry =>
            $"<STMTTRN>\r\n<TRNTYPE>OTHER\r\n<DTPOSTED>{entry.Date}120000[-3:BRT]\r\n<TRNAMT>{entry.Amount}\r\n<FITID>{entry.Id}\r\n<MEMO>{entry.Memo}\r\n</STMTTRN>\r\n"));

        return "OFXHEADER:100\r\nDATA:OFXSGML\r\nVERSION:102\r\nSECURITY:NONE\r\nENCODING:USASCII\r\nCHARSET:1252\r\nCOMPRESSION:NONE\r\nOLDFILEUID:NONE\r\nNEWFILEUID:NONE\r\n\r\n"
            + "<OFX>\r\n<BANKMSGSRSV1>\r\n<STMTTRNRS>\r\n<STMTRS>\r\n<CURDEF>BRL\r\n<BANKACCTFROM><BANKID>001<ACCTID>12345-6<ACCTTYPE>CHECKING</BANKACCTFROM>\r\n<BANKTRANLIST>\r\n<DTSTART>20261101<DTEND>20261130\r\n"
            + body + "</BANKTRANLIST>\r\n</STMTRS>\r\n</STMTTRNRS>\r\n</BANKMSGSRSV1>\r\n</OFX>\r\n";
    }

    public static MemoryStream Stream(string xml) => new(new UTF8Encoding(false).GetBytes(xml));

    public static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
}
