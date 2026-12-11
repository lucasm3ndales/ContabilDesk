using System.Text.Json;
using ContabilDesk.Core.Registry;

namespace ContabilDesk.Sefaz.Registry;

internal static class ReceitaJsonParser
{
    private const int ActiveSituationCode = 2;

    public static CnpjRegistration? Parse(string json, string source)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var legalName = ReadString(root, "razao_social")?.Trim();

        if (string.IsNullOrEmpty(legalName))
        {
            return null;
        }

        var description = ReadString(root, "descricao_situacao_cadastral")?.Trim();
        var code = ReadInt(root, "situacao_cadastral");
        var isActive = code == ActiveSituationCode || string.Equals(description, "ATIVA", StringComparison.OrdinalIgnoreCase);
        var situation = string.IsNullOrEmpty(description) ? (isActive ? "ATIVA" : "não informada") : description;

        return new CnpjRegistration(
            legalName,
            isActive,
            situation,
            ReadBool(root, "opcao_pelo_simples"),
            ReadBool(root, "opcao_pelo_mei"),
            ReadHistory(root),
            source);
    }

    private static List<TaxRegimeEntry> ReadHistory(JsonElement root)
    {
        var history = new List<TaxRegimeEntry>();

        if (!root.TryGetProperty("regime_tributario", out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return history;
        }

        foreach (var item in array.EnumerateArray())
        {
            var year = ReadInt(item, "ano");
            var form = ReadString(item, "forma_de_tributacao");

            if (year is not null && !string.IsNullOrWhiteSpace(form))
            {
                history.Add(new TaxRegimeEntry(year.Value, form));
            }
        }

        return history;
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int? ReadInt(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt32(out var number) => number,
            JsonValueKind.String when int.TryParse(value.GetString(), out var parsed) => parsed,
            _ => null
        };
    }

    private static bool ReadBool(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.True;
}
