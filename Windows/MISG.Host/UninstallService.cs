using System.Diagnostics;
using System.Text;

namespace MISG.Host;

public static class UninstallService
{
    public static void Schedule(string root, bool deleteEverything)
    {
        root = Path.GetFullPath(root);
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException("The MISG storage folder no longer exists.");

        var escapedRoot = root.Replace("'", "''");
        var script = deleteEverything
            ? $"Start-Sleep -Seconds 3; Remove-Item -LiteralPath '{escapedRoot}' -Recurse -Force -ErrorAction SilentlyContinue"
            : $"Start-Sleep -Seconds 3; Get-ChildItem -LiteralPath '{escapedRoot}' -Force | Where-Object {{ $_.Name -notin @('data','tools') }} | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue";
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = "-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand " + encoded,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.System)
        });
    }
}
