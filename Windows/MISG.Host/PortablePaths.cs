namespace MISG.Host;

public static class PortablePaths
{
    private static readonly string SettingsFile = Path.Combine(AppContext.BaseDirectory, "misg.settings");
    private static string _root = Path.GetFullPath(AppContext.BaseDirectory);

    public static string Root => Path.GetFullPath(_root);

    public static bool HasSavedDestination
    {
        get
        {
            try
            {
                if (File.Exists(SettingsFile) && Directory.Exists(File.ReadAllText(SettingsFile).Trim()))
                    return true;
                return File.Exists(Path.Combine(AppContext.BaseDirectory, "MISG-PORTABLE.ID"));
            }
            catch
            {
                return false;
            }
        }
    }

    public static void Initialize()
    {
        try
        {
            var portableMarker = Path.Combine(AppContext.BaseDirectory, "MISG-PORTABLE.ID");
            var saved = File.Exists(SettingsFile) ? File.ReadAllText(SettingsFile).Trim() : "";
            if (!string.IsNullOrWhiteSpace(saved) && Directory.Exists(saved))
                _root = saved;
            else if (File.Exists(portableMarker))
            {
                _root = AppContext.BaseDirectory;
                SaveSettings();
            }
        }
        catch
        {
        }

        if (HasSavedDestination)
            CreateDirectories();
    }

    public static void SetRoot(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Choose a destination folder.", nameof(path));
        _root = Path.GetFullPath(path);
        CreateDirectories();
        SaveSettings();
    }

    private static void SaveSettings()
    {
        File.WriteAllText(Path.Combine(Root, "misg.settings"), Root);
    }

    private static void CreateDirectories()
    {
        Directory.CreateDirectory(Path.Combine(Root, "data", "profiles"));
        Directory.CreateDirectory(Path.Combine(Root, "data", "backups"));
        Directory.CreateDirectory(Path.Combine(Root, "data", "logs"));
        Directory.CreateDirectory(Path.Combine(Root, "data", "config"));
        Directory.CreateDirectory(Path.Combine(Root, "data", "runtimes"));
        Directory.CreateDirectory(Path.Combine(Root, "data", "downloads"));
    }
}
