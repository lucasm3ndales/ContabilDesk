using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.Tests;

public sealed class FakeFileLauncher : IFileLauncher
{
    public List<string> Opened { get; } = [];

    public bool Answer { get; set; } = true;

    public Task<bool> OpenAsync(string path)
    {
        Opened.Add(path);
        return Task.FromResult(Answer);
    }
}
