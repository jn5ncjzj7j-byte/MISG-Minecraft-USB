using System.Diagnostics;
using System.Text.Json;
using System.Diagnostics;

namespace MISG.Agent;

internal static class Program
{
    private static readonly HashSet<string> LaunchedInstallations = new(StringComparer.OrdinalIgnoreCase);

    [STAThread]
    private static async Task Main()
    {
        using var mutex = new Mutex(true, "MISG.USB.Automation.Agent", out var created);
        if (!created)
            return;

        while (true)
        {
            try
            {
                ScanConnectedDrives();
            }
            catch
            {
            }

            await Task.Delay(2000);
        }
    }

    private static void ScanConnectedDrives()
    {
        var connected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady)
                    continue;

                var installation = Path.Combine(drive.RootDirectory.FullName, "MISG");
                var marker = Path.Combine(installation, "MISG-PORTABLE.ID");
                var host = Path.Combine(installation, "MISG.Host.exe");
                if (!File.Exists(marker) || !File.Exists(host))
                    continue;

                connected.Add(installation);
                var settingsPath = Path.Combine(installation, "data", "config", "automation.json");
                if (!File.Exists(settingsPath))
                    continue;

                var settings = JsonSerializer.Deserialize<AutomationSettings>(File.ReadAllText(settingsPath));
                if (settings is null || !settings.Enabled || string.IsNullOrWhiteSpace(settings.AutomaticServerId))
                    continue;

                if (Process.GetProcessesByName("MISG.Host").Any())
                    continue;

                if (!LaunchedInstallations.Add(installation))
                    continue;

                Process.Start(new ProcessStartInfo
                {
                    FileName = host,
                    Arguments = "--web-only --background",
                    WorkingDirectory = installation,
                    UseShellExecute = true
                });
            }
            catch
            {
            }
        }

        LaunchedInstallations.RemoveWhere(path => !connected.Contains(path));
    }

    private sealed class AutomationSettings
    {
        public bool Enabled { get; set; }
        public bool RunAtWindowsStartup { get; set; }
        public string AutomaticServerId { get; set; } = "";
    }
}
