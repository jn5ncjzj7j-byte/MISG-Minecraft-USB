using System.Text.Json;
using System.Runtime.InteropServices;

namespace MISG.Host;

public sealed class AutomationSettings
{
    public bool Enabled { get; set; }
    public bool RunAtWindowsStartup { get; set; }
    public string AutomaticServerId { get; set; } = "";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static AutomationSettings Load(string root)
    {
        var path = GetPath(root);
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<AutomationSettings>(File.ReadAllText(path)) ?? new AutomationSettings();
        }
        catch
        {
        }
        return new AutomationSettings();
    }

    public static void Save(string root, AutomationSettings settings)
    {
        var directory = Path.GetDirectoryName(GetPath(root))!;
        Directory.CreateDirectory(directory);
        File.WriteAllText(GetPath(root), JsonSerializer.Serialize(settings, JsonOptions));
        ApplyStartup(settings.RunAtWindowsStartup);
    }

    private static string GetPath(string root) => Path.Combine(root, "data", "config", "automation.json");

    private static void ApplyStartup(bool enabled)
    {
        var startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        Directory.CreateDirectory(startup);
        var shortcutPath = Path.Combine(startup, "MISG USB Automation.lnk");
        if (!enabled)
        {
            if (File.Exists(shortcutPath))
                File.Delete(shortcutPath);
            return;
        }

        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType is null)
            throw new InvalidOperationException("Windows shortcut support is unavailable.");
        var shell = Activator.CreateInstance(shellType);
        if (shell is null)
            throw new InvalidOperationException("Could not create the Windows startup shortcut.");
        try
        {
            dynamic shortcut = shell.GetType().InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath })!;
            shortcut.TargetPath = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "MISG.Host.exe");
            shortcut.Arguments = "--background";
            shortcut.WorkingDirectory = AppContext.BaseDirectory;
            shortcut.Description = "Start MISG USB automation after Windows sign-in";
            shortcut.Save();
        }
        finally
        {
            Marshal.FinalReleaseComObject(shell);
        }
    }
}
