using ContabilDesk.Core.Registry;

namespace ContabilDesk.Sefaz.Registry;

public sealed class FallbackCnpjLookup(IReadOnlyList<ICnpjLookup> providers) : ICnpjLookup
{
    public async Task<CnpjLookupResult> LookupAsync(string cnpj, CancellationToken cancellationToken = default)
    {
        foreach (var provider in providers)
        {
            var result = await provider.LookupAsync(cnpj, cancellationToken);

            if (result.Status != CnpjLookupStatus.Unavailable)
            {
                return result;
            }
        }

        return CnpjLookupResult.Unavailable();
    }
}
