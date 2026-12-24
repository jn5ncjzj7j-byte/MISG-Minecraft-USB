using System.Text.Json;
using System.Runtime.InteropServices;

namespace MISG.Host;

public sealed class AutomationSettings
{
    public bool Enabled { get; set; }
    public bool RunAtWindowsStartup { get; set; }
    public bool AutoConnectPlayit { get; set; }
    public bool AutoRestartOnCrash { get; set; }
    public bool ScheduledRestartEnabled { get; set; }
    public string ScheduledRestartTime { get; set; } = "04:00";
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
        var localDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MISG");
        var agentPath = Path.Combine(localDirectory, "MISG.Agent.exe");

        if (!enabled)
        {
            if (File.Exists(shortcutPath))
                File.Delete(shortcutPath);
            return;
        }

        var bundledAgent = Path.Combine(AppContext.BaseDirectory, "MISG.Agent.exe");
        if (!File.Exists(bundledAgent))
            throw new FileNotFoundException("The MISG USB monitor is missing from this installation.", bundledAgent);

        Directory.CreateDirectory(localDirectory);
        File.Copy(bundledAgent, agentPath, true);

        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType is null)
            throw new InvalidOperationException("Windows shortcut support is unavailable.");
        var shell = Activator.CreateInstance(shellType);
        if (shell is null)
            throw new InvalidOperationException("Could not create the Windows startup shortcut.");
        try
        {
            dynamic shortcut = shell.GetType().InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath })!;
            shortcut.TargetPath = agentPath;
            shortcut.WorkingDirectory = localDirectory;
            shortcut.Description = "Detect MISG USB drives and start the selected Minecraft server";
            shortcut.Save();
        }
        finally
        {
            Marshal.FinalReleaseComObject(shell);
        }
    }
}
