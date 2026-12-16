using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Periods;

namespace ContabilDesk.Tests.Shared;

public sealed class FakeDocumentStorage : IDocumentStorage
{
    private readonly Dictionary<string, byte[]> _contents = [];

    public List<(string SourcePath, string CompanyCnpj, YearMonth YearMonth, string Hash, string OriginalName)> Stored { get; } = [];

    public Exception? FailWith { get; set; }

    public Task<string> StoreAsync(string sourcePath, string companyCnpj, YearMonth yearMonth, string sha256Hash, string originalName)
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }

        Stored.Add((sourcePath, companyCnpj, yearMonth, sha256Hash, originalName));
        var storedPath = $"{companyCnpj}/{yearMonth}/{sha256Hash[..12]}_{originalName}";
        _contents[storedPath] = File.ReadAllBytes(sourcePath);
        return Task.FromResult(storedPath);
    }

    public Task<string> MoveAsync(string storedPath, string companyCnpj, YearMonth yearMonth, string sha256Hash, string originalName)
    {
        var newPath = $"{companyCnpj}/{yearMonth}/{sha256Hash[..12]}_{originalName}";

        if (newPath != storedPath)
        {
            _contents[newPath] = _contents[storedPath];
            _contents.Remove(storedPath);
        }

        Moved.Add((storedPath, newPath));
        return Task.FromResult(newPath);
    }

    public List<(string Previous, string Current)> Moved { get; } = [];

    public bool Contains(string storedPath) => _contents.ContainsKey(storedPath);

    public string Locate(string storedPath) => "/documentos/" + storedPath;

    public Task<Stream> OpenReadAsync(string storedPath) => Task.FromResult<Stream>(new MemoryStream(_contents[storedPath]));
}
