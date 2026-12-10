namespace MISG.Host;

public static class PortablePaths
{
    public static string Root => Path.GetFullPath(AppContext.BaseDirectory);

    public static void Initialize()
    {
        Directory.CreateDirectory(Path.Combine(Root, "data", "profiles"));
        Directory.CreateDirectory(Path.Combine(Root, "data", "backups"));
        Directory.CreateDirectory(Path.Combine(Root, "data", "logs"));
        Directory.CreateDirectory(Path.Combine(Root, "data", "config"));
    }
}
