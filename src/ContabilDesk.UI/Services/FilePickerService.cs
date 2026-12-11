using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace ContabilDesk.UI.Services;

public sealed class FilePickerService(Func<Window?> ownerProvider) : IFilePickerService
{
    public async Task<IReadOnlyList<string>> PickFilesAsync(string title)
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
            FileTypeFilter =
            [
                new FilePickerFileType("Notas, extratos e planilhas") { Patterns = ["*.xml", "*.ofx", "*.pdf", "*.xlsx", "*.xlsm"] },
                FilePickerFileTypes.All
            ]
        });

        return files.Select(file => file.TryGetLocalPath()).OfType<string>().ToList();
    }
}
