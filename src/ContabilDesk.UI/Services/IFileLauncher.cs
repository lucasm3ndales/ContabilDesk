namespace ContabilDesk.UI.Services;

public interface IFileLauncher
{
    Task<bool> OpenAsync(string path);
}
