namespace ContabilDesk.Core.Registry;

public sealed record CnpjLookupResult(CnpjLookupStatus Status, CnpjRegistration? Registration = null)
{
    public static CnpjLookupResult Found(CnpjRegistration registration) => new(CnpjLookupStatus.Found, registration);

    public static CnpjLookupResult NotFound() => new(CnpjLookupStatus.NotFound);

    public static CnpjLookupResult Unavailable() => new(CnpjLookupStatus.Unavailable);
}
