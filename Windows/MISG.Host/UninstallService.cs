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
        var parentDirectory = Path.GetDirectoryName(root) ?? root;
        var logPath = Path.Combine(parentDirectory, "MISG-Uninstall-Log.txt");
        var escapedLogPath = logPath.Replace("'", "''");

        var script = deleteEverything
            ? $@"
Start-Sleep -Seconds 3
$removeErrors = @()
Remove-Item -LiteralPath '{escapedRoot}' -Recurse -Force -ErrorAction SilentlyContinue -ErrorVariable +removeErrors
$stillThere = Test-Path -LiteralPath '{escapedRoot}'
$log = @()
$log += ('[' + (Get-Date).ToString('o') + '] MISG uninstall (delete everything) finished.')
if ($stillThere) {{ $log += 'WARNING: Some files could not be removed. The MISG folder still exists.' }} else {{ $log += 'All MISG files were removed successfully.' }}
foreach ($e in $removeErrors) {{ $log += ('  - ' + $e.ToString()) }}
try {{ $log | Out-File -FilePath '{escapedLogPath}' -Append -Encoding utf8 }} catch {{}}
"
            : $@"
Start-Sleep -Seconds 3
$failed = @()
$removeErrors = @()
$targets = Get-ChildItem -LiteralPath '{escapedRoot}' -Force -ErrorAction SilentlyContinue -ErrorVariable +removeErrors | Where-Object {{ $_.Name -notin @('data','tools') }}
foreach ($item in $targets) {{
    $itemErrors = @()
    Remove-Item -LiteralPath $item.FullName -Recurse -Force -ErrorAction SilentlyContinue -ErrorVariable +itemErrors
    foreach ($e in $itemErrors) {{ $failed += $e.ToString() }}
}}
foreach ($e in $removeErrors) {{ $failed += $e.ToString() }}
$log = @()
$log += ('[' + (Get-Date).ToString('o') + '] MISG uninstall (keep server data) finished.')
if ($failed.Count -eq 0) {{ $log += 'MISG application files were removed. Server data, worlds, runtimes and tools were kept.' }} else {{ $log += 'WARNING: Some application files could not be removed.' }}
foreach ($line in $failed) {{ $log += ('  - ' + $line) }}
try {{ $log | Out-File -FilePath '{escapedLogPath}' -Append -Encoding utf8 }} catch {{}}
";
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
