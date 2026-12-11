namespace ContabilDesk.UI.Services;

public interface IFilePickerService
{
    Task<IReadOnlyList<string>> PickFilesAsync(string title);
}
