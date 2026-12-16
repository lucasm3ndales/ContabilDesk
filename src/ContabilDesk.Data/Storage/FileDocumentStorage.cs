using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Periods;

namespace ContabilDesk.Data.Storage;

public sealed class FileDocumentStorage(string rootFolder) : IDocumentStorage
{
    private const int NameMaxLength = 120;
    private const int HashPrefixLength = 12;

    public async Task<string> StoreAsync(string sourcePath, string companyCnpj, YearMonth yearMonth, string sha256Hash, string originalName)
    {
        var relativePath = string.Join('/', companyCnpj, yearMonth.ToString(), $"{sha256Hash[..HashPrefixLength]}_{SafeName(originalName)}");
        var destination = Path.Combine(rootFolder, relativePath.Replace('/', Path.DirectorySeparatorChar));

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

        if (!File.Exists(destination))
        {
            await using var source = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            await using var target = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await source.CopyToAsync(target);
        }

        return relativePath;
    }

    public Task<string> MoveAsync(string storedPath, string companyCnpj, YearMonth yearMonth, string sha256Hash, string originalName)
    {
        var relativePath = string.Join('/', companyCnpj, yearMonth.ToString(), $"{sha256Hash[..HashPrefixLength]}_{SafeName(originalName)}");
        var source = Resolve(storedPath);
        var destination = Resolve(relativePath);

        if (string.Equals(source, destination, StringComparison.Ordinal))
        {
            return Task.FromResult(relativePath);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

        if (File.Exists(destination))
        {
            File.Delete(source);
        }
        else
        {
            File.Move(source, destination);
        }

        return Task.FromResult(relativePath);
    }

    public string Locate(string storedPath) => Resolve(storedPath);

    private string Resolve(string storedPath)
    {
        var root = Path.GetFullPath(rootFolder) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(rootFolder, storedPath.Replace('/', Path.DirectorySeparatorChar)));

        if (!full.StartsWith(root, StringComparison.Ordinal))
        {
            throw new IOException("Caminho fora da pasta de documentos.");
        }

        return full;
    }

    private static readonly char[] ForbiddenCharacters = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    public Task<Stream> OpenReadAsync(string storedPath) =>
        Task.FromResult<Stream>(new FileStream(Resolve(storedPath), FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true));

    private static string SafeName(string originalName)
    {
        var lastSegment = originalName.Split('/', '\\')[^1];
        var cleaned = new string(lastSegment.Select(character => char.IsControl(character) || ForbiddenCharacters.Contains(character) ? '_' : character).ToArray()).Trim().TrimStart('.');

        if (cleaned.Length == 0)
        {
            return "arquivo";
        }

        if (cleaned.Length <= NameMaxLength)
        {
            return cleaned;
        }

        var extension = Path.GetExtension(cleaned);
        var keep = Math.Max(1, NameMaxLength - extension.Length);

        return cleaned[..keep] + extension;
    }
}
