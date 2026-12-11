using System.Text;
using System.Xml;
using ContabilDesk.Core.Entities;

namespace ContabilDesk.Core.Documents;

public static class DocumentKindDetector
{
    private const int HeaderLength = 2048;
    private const int MaxXmlNodes = 4000;
    private const long MaxXmlCharacters = 60_000_000;

    public const string UnknownMessage = "Tipo de arquivo não reconhecido.";
    public const string EmptyMessage = "Arquivo vazio.";
    public const string InvalidXmlMessage = "XML inválido ou incompleto.";
    public const string PdfMessage = "PDF, conferir: o tipo (extrato ou holerite) é definido na leitura do conteúdo.";

    private static readonly string[] PaySlipWords = ["holerite", "contracheque", "recibo de pagamento", "pagamento de salario"];
    private static readonly string[] StatementWords = ["extrato"];
    private static readonly string[] PayrollWords = ["folha", "lancamentos"];

    public static DocumentDetection Detect(string fileName, Stream content)
    {
        var header = ReadHeader(content);

        if (header.Length == 0)
        {
            return Unrecognized(EmptyMessage);
        }

        if (StartsWith(header, "%PDF-"))
        {
            return DetectPdf(fileName);
        }

        if (header.Length >= 4 && header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x03 && header[3] == 0x04)
        {
            return DetectSpreadsheet(fileName);
        }

        var text = Encoding.Latin1.GetString(header);

        if (text.Contains("OFXHEADER", StringComparison.OrdinalIgnoreCase) || text.Contains("<OFX", StringComparison.OrdinalIgnoreCase))
        {
            return new DocumentDetection(DocumentKind.Ofx, string.Empty);
        }

        return text.TrimStart('﻿', 'ï', '»', '¿', ' ', '\t', '\r', '\n').StartsWith('<')
            ? DetectXml(content)
            : Unrecognized(UnknownMessage);
    }

    private static DocumentDetection DetectPdf(string fileName)
    {
        var name = Normalize(fileName);

        if (PaySlipWords.Any(name.Contains))
        {
            return new DocumentDetection(DocumentKind.PaySlip, PdfMessage);
        }

        return StatementWords.Any(name.Contains)
            ? new DocumentDetection(DocumentKind.PdfStatement, PdfMessage)
            : new DocumentDetection(DocumentKind.Pdf, PdfMessage);
    }

    private static DocumentDetection DetectSpreadsheet(string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();

        return extension is ".xlsx" or ".xlsm" && PayrollWords.Any(Normalize(fileName).Contains)
            ? new DocumentDetection(DocumentKind.Payroll, string.Empty)
            : Unrecognized(UnknownMessage);
    }

    private static DocumentDetection DetectXml(Stream content)
    {
        content.Position = 0;

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreWhitespace = true,
            MaxCharactersInDocument = MaxXmlCharacters
        };

        try
        {
            using var reader = XmlReader.Create(content, settings);
            var insideInfNFe = false;
            var nodes = 0;

            while (reader.Read() && nodes++ < MaxXmlNodes)
            {
                if (reader.NodeType != XmlNodeType.Element)
                {
                    continue;
                }

                var name = reader.LocalName.ToLowerInvariant();

                if (name.Contains("nfse"))
                {
                    return new DocumentDetection(DocumentKind.NFSe, string.Empty);
                }

                if (name == "infnfe")
                {
                    insideInfNFe = true;
                }
                else if (insideInfNFe && name == "mod")
                {
                    return ClassifyModel(reader.ReadElementContentAsString().Trim());
                }
            }
        }
        catch (XmlException)
        {
            return Unrecognized(InvalidXmlMessage);
        }

        return Unrecognized(UnknownMessage);
    }

    private static DocumentDetection ClassifyModel(string model) => model switch
    {
        "55" => new DocumentDetection(DocumentKind.NFe, string.Empty),
        "65" => new DocumentDetection(DocumentKind.NFCe, string.Empty),
        _ => Unrecognized($"Modelo de nota não suportado (modelo {model}).")
    };

    private static DocumentDetection Unrecognized(string message) => new(DocumentKind.Unknown, message);

    private static byte[] ReadHeader(Stream content)
    {
        content.Position = 0;
        var buffer = new byte[HeaderLength];
        var total = 0;
        int read;

        while (total < buffer.Length && (read = content.Read(buffer, total, buffer.Length - total)) > 0)
        {
            total += read;
        }

        return buffer[..total];
    }

    private static bool StartsWith(byte[] header, string prefix) =>
        header.Length >= prefix.Length && Encoding.ASCII.GetString(header, 0, prefix.Length) == prefix;

    private static string Normalize(string fileName)
    {
        var decomposed = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant().Normalize(NormalizationForm.FormD);

        return new string(decomposed.Where(character => char.GetUnicodeCategory(character) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray())
            .Replace('_', ' ')
            .Replace('-', ' ');
    }
}
