using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Validation;

namespace ContabilDesk.Core.Invoices;

public static class InvoiceReader
{
    public const long MaxXmlSize = 10L * 1024 * 1024;
    public const string InvalidXmlMessage = "XML inválido ou incompleto.";
    public const string TooBigMessage = "XML grande demais para leitura (mais de 10 MB).";
    public const string MissingKeyMessage = "XML sem chave de acesso válida.";
    public const string UnsupportedMessage = "Tipo de nota não suportado para leitura.";

    private const int AccessKeyLength = 44;
    private const int NationalNfseKeyLength = 50;

    public static InvoiceReadResult Read(Stream content, DocumentKind kind)
    {
        if (content.Length > MaxXmlSize)
        {
            return InvoiceReadResult.Failure(TooBigMessage);
        }

        XDocument document;

        try
        {
            content.Position = 0;
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreComments = true };
            using var reader = XmlReader.Create(content, settings);
            document = XDocument.Load(reader);
        }
        catch (XmlException)
        {
            return InvoiceReadResult.Failure(InvalidXmlMessage);
        }

        var root = document.Root;

        if (root is null)
        {
            return InvoiceReadResult.Failure(InvalidXmlMessage);
        }

        var reading = new Reading();

        return kind switch
        {
            DocumentKind.NFe or DocumentKind.NFCe => reading.ReadProduct(root, kind),
            DocumentKind.NFSe => reading.ReadService(root),
            _ => InvoiceReadResult.Failure(UnsupportedMessage)
        };
    }

    private sealed class Reading
    {
        private string? _error;

        public InvoiceReadResult ReadProduct(XElement root, DocumentKind kind)
        {
            var info = Find(root, "infNFe");

            if (info is null)
            {
                return InvoiceReadResult.Failure(InvalidXmlMessage);
            }

            var key = ExtractKey((string?)info.Attribute("Id"), "NFe");

            if (key.Length != AccessKeyLength)
            {
                key = Digits(Text(Find(root, "chNFe")));
            }

            if (key.Length != AccessKeyLength)
            {
                return InvoiceReadResult.Failure(MissingKeyMessage);
            }

            var identification = Child(info, "ide");
            var issuer = Child(info, "emit");
            var recipient = Child(info, "dest");
            var totals = Path(info, "total", "ICMSTot");
            var reform = Path(info, "total", "IBSCBSTot");
            var issuedAt = Date(Text(Child(identification, "dhEmi")).Length > 0 ? Child(identification, "dhEmi") : Child(identification, "dEmi"), "data de emissão");
            var issuerCnpj = Text(Child(issuer, "CNPJ"));
            var recipientCnpj = Text(Child(recipient, "CNPJ"));
            var total = Money(totals, "vNF", true);
            var icms = Money(totals, "vICMS", false);
            var pis = Money(totals, "vPIS", false);
            var cofins = Money(totals, "vCOFINS", false);
            var ibs = Money(Path(reform, "gIBS"), "vIBS", false);
            var cbs = Money(Path(reform, "gCBS"), "vCBS", false);
            var items = new List<ParsedInvoiceItem>();

            foreach (var detail in info.Elements().Where(element => element.Name.LocalName == "det"))
            {
                var product = Child(detail, "prod");
                items.Add(new ParsedInvoiceItem(
                    int.TryParse((string?)detail.Attribute("nItem"), NumberStyles.None, CultureInfo.InvariantCulture, out var order) ? order : items.Count + 1,
                    Text(Child(product, "xProd")),
                    Money(product, "qCom", false),
                    Money(product, "vUnCom", false),
                    Money(product, "vProd", false),
                    Text(Child(product, "NCM")),
                    Text(Child(product, "CFOP"))));
            }

            return Finish(() => new ParsedInvoice(
                kind,
                key,
                Text(Child(identification, "nNF")),
                Text(Child(identification, "serie")),
                issuedAt,
                Cnpj.Normalize(issuerCnpj),
                issuerCnpj.Length > 0 ? Text(Child(issuer, "xNome")) : string.Empty,
                Cnpj.Normalize(recipientCnpj),
                recipientCnpj.Length > 0 ? Text(Child(recipient, "xNome")) : string.Empty,
                total,
                icms,
                pis,
                cofins,
                0m,
                ibs,
                cbs,
                false,
                items));
        }

        public InvoiceReadResult ReadService(XElement root)
        {
            var national = Find(root, "infNFSe");

            if (national is not null)
            {
                return ReadNationalService(national);
            }

            var info = Find(root, "InfNfse");

            return info is null ? InvoiceReadResult.Failure(InvalidXmlMessage) : ReadAbrasfService(info);
        }

        private InvoiceReadResult ReadNationalService(XElement info)
        {
            var key = ExtractKey((string?)info.Attribute("Id"), "NFS");

            if (key.Length != NationalNfseKeyLength)
            {
                return InvoiceReadResult.Failure(MissingKeyMessage);
            }

            var declaration = Child(info, "DPS") is { } dps ? Child(dps, "infDPS") : Find(info, "infDPS");
            var issuer = Child(info, "emit");
            var taker = Child(declaration, "toma");
            var values = Child(declaration, "valores");
            var infoValues = Child(info, "valores");
            var issuedNode = Child(declaration, "dhEmi") ?? Child(info, "dhProc");
            var issuerCnpj = Text(Child(issuer, "CNPJ"));
            var takerCnpj = Text(Child(taker, "CNPJ"));
            var total = Money(Child(values, "vServPrest"), "vServ", true);
            var iss = Money(infoValues, "vISSQN", false);
            var pis = Money(Find(values, "piscofins"), "vPis", false);
            var cofins = Money(Find(values, "piscofins"), "vCofins", false);
            var retention = Text(Find(values, "tpRetISSQN"));
            var description = Text(Find(declaration, "xDescServ"));

            return Finish(() => new ParsedInvoice(
                DocumentKind.NFSe,
                key,
                Text(Child(info, "nNFSe")),
                Text(Child(declaration, "serie")),
                Date(issuedNode, "data de emissão"),
                Cnpj.Normalize(issuerCnpj),
                issuerCnpj.Length > 0 ? Text(Child(issuer, "xNome")) : string.Empty,
                Cnpj.Normalize(takerCnpj),
                takerCnpj.Length > 0 ? Text(Child(taker, "xNome")) : string.Empty,
                total,
                0m,
                pis,
                cofins,
                iss,
                0m,
                0m,
                retention is "2" or "3",
                [new ParsedInvoiceItem(1, description, 1m, total, total, string.Empty, string.Empty)]));
        }

        private InvoiceReadResult ReadAbrasfService(XElement info)
        {
            var number = Text(Child(info, "Numero"));
            var issuer = Child(info, "PrestadorServico") ?? Child(info, "Prestador");
            var taker = Child(info, "TomadorServico") ?? Child(info, "Tomador");
            var service = Child(info, "Servico");
            var values = Child(service, "Valores");
            var issuerCnpj = Cnpj.Normalize(Text(Find(issuer, "Cnpj")));
            var takerCnpj = Cnpj.Normalize(Text(Find(taker, "Cnpj")));
            var cityCode = Text(Child(service, "CodigoMunicipio"));
            var total = Money(values, "ValorServicos", true);
            var iss = Money(values, "ValorIss", false);
            var pis = Money(values, "ValorPis", false);
            var cofins = Money(values, "ValorCofins", false);
            var description = Text(Child(service, "Discriminacao"));
            var series = Text(Path(info, "DeclaracaoPrestacaoServico", "InfDeclaracaoPrestacaoServico", "Rps", "IdentificacaoRps", "Serie"));

            if (number.Length == 0 || issuerCnpj.Length == 0)
            {
                return InvoiceReadResult.Failure(MissingKeyMessage);
            }

            var key = $"NFSE-{(cityCode.Length > 0 ? cityCode : "0")}-{issuerCnpj}-{number}";

            return Finish(() => new ParsedInvoice(
                DocumentKind.NFSe,
                key,
                number,
                series,
                Date(Child(info, "DataEmissao"), "data de emissão"),
                issuerCnpj,
                issuerCnpj.Length > 0 ? Text(Child(issuer, "RazaoSocial")) : string.Empty,
                takerCnpj,
                takerCnpj.Length > 0 ? Text(Child(taker, "RazaoSocial")) : string.Empty,
                total,
                0m,
                pis,
                cofins,
                iss,
                0m,
                0m,
                Text(Child(values, "IssRetido")) == "1",
                [new ParsedInvoiceItem(1, description, 1m, total, total, string.Empty, string.Empty)]));
        }

        private InvoiceReadResult Finish(Func<ParsedInvoice> build) =>
            _error is null ? InvoiceReadResult.Success(build()) : InvoiceReadResult.Failure(_error);

        private decimal Money(XElement? parent, string name, bool required)
        {
            var node = Child(parent, name);
            var text = Text(node);

            if (text.Length == 0)
            {
                if (required)
                {
                    _error ??= $"Campo obrigatório ausente na nota: {name}.";
                }

                return 0m;
            }

            if (decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
            {
                return value;
            }

            _error ??= $"Valor inválido no campo {name}: {text}.";
            return 0m;
        }

        private DateTime Date(XElement? node, string label)
        {
            var text = Text(node);

            if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var value))
            {
                return value.DateTime;
            }

            _error ??= text.Length == 0 ? $"Campo obrigatório ausente na nota: {label}." : $"Valor inválido em {label}: {text}.";
            return default;
        }
    }

    private static XElement? Child(XElement? parent, string name) =>
        parent?.Elements().FirstOrDefault(element => element.Name.LocalName == name);

    private static XElement? Path(XElement? parent, params string[] names)
    {
        var current = parent;

        foreach (var name in names)
        {
            current = Child(current, name);
        }

        return current;
    }

    private static XElement? Find(XElement? parent, string name) =>
        parent?.DescendantsAndSelf().FirstOrDefault(element => element.Name.LocalName == name);

    private static string Text(XElement? element) => element?.Value.Trim() ?? string.Empty;

    private static string ExtractKey(string? id, string prefix)
    {
        if (id is null || !id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        var rest = id[prefix.Length..];

        return rest.All(char.IsAsciiDigit) ? rest : string.Empty;
    }

    private static string Digits(string value) => new(value.Where(char.IsAsciiDigit).ToArray());
}
