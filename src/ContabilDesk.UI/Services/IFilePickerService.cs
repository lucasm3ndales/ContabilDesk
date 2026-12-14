namespace ContabilDesk.UI.Services;

public interface IFilePickerService
{
    Task<IReadOnlyList<string>> PickFilesAsync(string title);

    Task<IReadOnlyList<string>> PickParametersAsync(string title);

    Task<string?> PickFolderAsync(string title);
}
