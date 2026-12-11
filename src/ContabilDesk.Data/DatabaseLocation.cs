namespace ContabilDesk.Data;

public static class DatabaseLocation
{
    public static string DefaultPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ContabilDesk",
        "contabildesk.db");

    public static string DocumentsFolder(string databasePath) => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(databasePath))!, "documents");
}
