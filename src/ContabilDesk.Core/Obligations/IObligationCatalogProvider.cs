namespace ContabilDesk.Core.Obligations;

public interface IObligationCatalogProvider
{
    Task<ObligationCatalog> LoadAsync();

    Task<ObligationCatalog> ImportAsync(string path);
}
