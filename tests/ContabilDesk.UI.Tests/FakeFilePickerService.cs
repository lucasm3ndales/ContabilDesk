using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.Tests;

public sealed class FakeFilePickerService : IFilePickerService
{
    public IReadOnlyList<string> Answer { get; set; } = [];

    public Exception? FailWith { get; set; }

    public List<string> Titles { get; } = [];

    public Task<IReadOnlyList<string>> PickFilesAsync(string title)
    {
        Titles.Add(title);

        if (FailWith is not null)
        {
            throw FailWith;
        }

        return Task.FromResult(Answer);
    }
}
