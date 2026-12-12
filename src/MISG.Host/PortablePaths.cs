namespace MISG.Host;

public static class PortablePaths
{
    private static readonly string SettingsDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MISG");
    private static readonly string SettingsFile = Path.Combine(SettingsDirectory, "destination.txt");
    private static string _root = Path.GetFullPath(AppContext.BaseDirectory);

    public static string Root => Path.GetFullPath(_root);

    public static bool HasSavedDestination
    {
        get
        {
            try { return File.Exists(SettingsFile) && Directory.Exists(File.ReadAllText(SettingsFile).Trim()); }
            catch { return false; }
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
        Directory.CreateDirectory(SettingsDirectory);
        File.WriteAllText(SettingsFile, _root);
    }

    private static void CreateDirectories()
    {
        Directory.CreateDirectory(Path.Combine(Root, "data", "profiles"));
        Directory.CreateDirectory(Path.Combine(Root, "data", "backups"));
        Directory.CreateDirectory(Path.Combine(Root, "data", "logs"));
        Directory.CreateDirectory(Path.Combine(Root, "data", "config"));
        Directory.CreateDirectory(Path.Combine(Root, "data", "runtimes"));
    }
}
