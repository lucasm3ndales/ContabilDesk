using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace ContabilDesk.UI.Services;

public sealed class FileLauncher(Func<Window?> ownerProvider) : IFileLauncher
{
    public async Task<bool> OpenAsync(string path)
    {
        var owner = ownerProvider();

        return owner is not null && File.Exists(path) && await owner.Launcher.LaunchFileInfoAsync(new FileInfo(path));
    }
}
