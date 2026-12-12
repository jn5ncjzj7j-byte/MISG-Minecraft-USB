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
                if (File.Exists(SettingsFile))
                    return Directory.Exists(File.ReadAllText(SettingsFile).Trim());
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
            if (File.Exists(SettingsFile))
            {
                var saved = File.ReadAllText(SettingsFile).Trim();
                if (Directory.Exists(saved))
                    _root = saved;
            }
            else if (File.Exists(Path.Combine(AppContext.BaseDirectory, "MISG-PORTABLE.ID")))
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
        File.WriteAllText(SettingsFile, Root);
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
