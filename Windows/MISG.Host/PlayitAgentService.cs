using System.Diagnostics;

namespace MISG.Host;

public static class PlayitAgentService
{
    public static bool ConnectIfInstalled()
    {
        var agentPath = Path.Combine(PortablePaths.Root, "tools", "playit", "playit-gui.exe");
        if (!File.Exists(agentPath))
            return false;

        var processName = Path.GetFileNameWithoutExtension(agentPath);
        if (Process.GetProcessesByName(processName).Length > 0)
            return true;

        Process.Start(new ProcessStartInfo
        {
            FileName = agentPath,
            WorkingDirectory = Path.GetDirectoryName(agentPath)!,
            UseShellExecute = true
        });
        return true;
    }
}
