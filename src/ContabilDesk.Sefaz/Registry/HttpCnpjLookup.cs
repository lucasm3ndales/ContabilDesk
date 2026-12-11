using System.Net;
using ContabilDesk.Core.Registry;

namespace ContabilDesk.Sefaz.Registry;

public sealed class HttpCnpjLookup(HttpClient client, string addressTemplate, string source) : ICnpjLookup
{
    public async Task<CnpjLookupResult> LookupAsync(string cnpj, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await client.GetAsync(string.Format(addressTemplate, Uri.EscapeDataString(cnpj)), cancellationToken);

            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
            {
                return CnpjLookupResult.NotFound();
            }

            if (!response.IsSuccessStatusCode)
            {
                return CnpjLookupResult.Unavailable();
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var registration = ReceitaJsonParser.Parse(json, source);

            return registration is null ? CnpjLookupResult.Unavailable() : CnpjLookupResult.Found(registration);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or InvalidOperationException)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            return CnpjLookupResult.Unavailable();
        }
    }
}
