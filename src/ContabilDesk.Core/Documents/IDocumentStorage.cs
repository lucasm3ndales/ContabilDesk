using ContabilDesk.Core.Periods;

namespace ContabilDesk.Core.Documents;

public interface IDocumentStorage
{
    Task<string> StoreAsync(string sourcePath, string companyCnpj, YearMonth yearMonth, string sha256Hash, string originalName);

    Task<string> MoveAsync(string storedPath, string companyCnpj, YearMonth yearMonth, string sha256Hash, string originalName);

    Task<Stream> OpenReadAsync(string storedPath);

    string Locate(string storedPath);
}
