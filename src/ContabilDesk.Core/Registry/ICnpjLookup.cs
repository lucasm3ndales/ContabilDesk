namespace ContabilDesk.Core.Registry;

public interface ICnpjLookup
{
    Task<CnpjLookupResult> LookupAsync(string cnpj, CancellationToken cancellationToken = default);
}
