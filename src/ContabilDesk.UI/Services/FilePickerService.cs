using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace ContabilDesk.UI.Services;

public sealed class FilePickerService(Func<Window?> ownerProvider) : IFilePickerService
{
    public Task<IReadOnlyList<string>> PickFilesAsync(string title) => OpenAsync(title,
    [
        new FilePickerFileType("Notas, extratos e planilhas") { Patterns = ["*.xml", "*.ofx", "*.pdf", "*.xlsx", "*.xlsm"] },
        FilePickerFileTypes.All
    ]);

    public Task<IReadOnlyList<string>> PickParametersAsync(string title) => OpenAsync(title,
    [
        new FilePickerFileType("Parâmetros (JSON)") { Patterns = ["*.json"] },
        FilePickerFileTypes.All
    ]);

    public async Task<string?> PickFolderAsync(string title)
    {
        var owner = ownerProvider();

        if (owner is null)
        {
            return null;
        }

        var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, AllowMultiple = false });

        return folders.Select(folder => folder.TryGetLocalPath()).OfType<string>().FirstOrDefault();
    }

    private async Task<IReadOnlyList<string>> OpenAsync(string title, IReadOnlyList<FilePickerFileType> types)
    {
        var owner = ownerProvider();

        if (owner is null)
        {
            return [];
        }

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = true,
            FileTypeFilter = types
        });

        return files.Select(file => file.TryGetLocalPath()).OfType<string>().ToList();
    }
}
