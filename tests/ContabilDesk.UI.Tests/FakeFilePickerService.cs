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

    public IReadOnlyList<string> ParametersAnswer { get; set; } = [];

    public string? FolderAnswer { get; set; }

    public Task<IReadOnlyList<string>> PickParametersAsync(string title)
    {
        Titles.Add(title);
        return Task.FromResult(ParametersAnswer);
    }

    public string? SaveAnswer { get; set; }

    public string? SuggestedName { get; private set; }

    public Task<string?> SaveSpreadsheetAsync(string title, string suggestedName)
    {
        Titles.Add(title);
        SuggestedName = suggestedName;
        return Task.FromResult(SaveAnswer);
    }

    public string? AttachmentAnswer { get; set; }

    public Task<string?> PickAttachmentAsync(string title)
    {
        Titles.Add(title);
        return Task.FromResult(AttachmentAnswer);
    }

    public Task<string?> PickFolderAsync(string title)
    {
        Titles.Add(title);
        return Task.FromResult(FolderAnswer);
    }
}
