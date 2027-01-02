using System.Runtime.InteropServices;

namespace MISG.Host;

public static class PortableSetupService
{
    public static string InstallTo(string destination, bool createShortcuts, bool webOnly = false)
    {
        if (string.IsNullOrWhiteSpace(destination))
            throw new ArgumentException("Choose a destination folder.", nameof(destination));

        var source = Path.GetFullPath(AppContext.BaseDirectory);
        var target = File.Exists(Path.Combine(destination, "MISG-PORTABLE.ID")) || File.Exists(Path.Combine(destination, "MISG.Host.exe")) || File.Exists(Path.Combine(destination, "MISG.WebHost.exe")) ? Path.GetFullPath(destination) : Path.GetFullPath(Path.Combine(destination, "MISG"));
        if (target.StartsWith(source, StringComparison.OrdinalIgnoreCase) ||
            source.StartsWith(target, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a different destination folder. The source and destination cannot overlap.");

        Directory.CreateDirectory(target);
        if (webOnly)
        {
            var webHost = Path.Combine(source, "MISG.WebHost.exe");
            if (!File.Exists(webHost))
                throw new FileNotFoundException("MISG Web Host executable was not found.", webHost);
            File.Copy(webHost, Path.Combine(target, "MISG.WebHost.exe"), true);
            var assets = Path.Combine(source, "Assets");
            if (Directory.Exists(assets))
                CopyDirectory(assets, Path.Combine(target, "Assets"));
        }
        else
        {
            CopyDirectory(source, target);
        }
        var settingsFile = Path.Combine(source, "misg.settings");
        var dataRoot = File.Exists(settingsFile) ? File.ReadAllText(settingsFile).Trim() : PortablePaths.Root;
        var dataSource = Path.Combine(dataRoot, "data");
        if (!Directory.Exists(dataSource))
            dataSource = Path.Combine(source, "data");
        if (Directory.Exists(dataSource) && !string.Equals(Path.GetFullPath(dataSource), Path.GetFullPath(Path.Combine(target, "data")), StringComparison.OrdinalIgnoreCase))
            CopyDirectory(dataSource, Path.Combine(target, "data"));
        File.WriteAllText(Path.Combine(target, "MISG-PORTABLE.ID"), "MISG Minecraft Server Portable");
        File.WriteAllText(Path.Combine(target, "misg.settings"), target);
        if (createShortcuts)
            CreateLaunchers(target, webOnly);

        var executable = Path.Combine(target, webOnly ? "MISG.WebHost.exe" : "MISG.Host.exe");
        if (!File.Exists(executable))
            throw new FileNotFoundException("MISG executable was not copied to the destination folder.", executable);

        return executable;
    }

    public static void CopyUsbToUsb(string source, string destination, bool createShortcuts, bool webOnly = false)
    {
        source = Path.GetFullPath(source);
        destination = Path.GetFullPath(destination);
        var target = File.Exists(Path.Combine(destination, "MISG-PORTABLE.ID")) || File.Exists(Path.Combine(destination, "MISG.Host.exe")) || File.Exists(Path.Combine(destination, "MISG.WebHost.exe")) ? Path.GetFullPath(destination) : Path.GetFullPath(Path.Combine(destination, "MISG"));
        if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase) ||
            target.StartsWith(source + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            source.StartsWith(target + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose two different storage locations.");

        if (!File.Exists(Path.Combine(source, "MISG-PORTABLE.ID")) &&
            !File.Exists(Path.Combine(source, webOnly ? "MISG.WebHost.exe" : "MISG.Host.exe")))
            throw new DirectoryNotFoundException("The source folder does not contain the selected MISG installation type.");

        Directory.CreateDirectory(target);
        if (webOnly)
        {
            var webHost = Path.Combine(source, "MISG.WebHost.exe");
            if (!File.Exists(webHost))
                throw new FileNotFoundException("MISG Web Host executable was not found.", webHost);
            File.Copy(webHost, Path.Combine(target, "MISG.WebHost.exe"), true);
            var assets = Path.Combine(source, "Assets");
            if (Directory.Exists(assets))
                CopyDirectory(assets, Path.Combine(target, "Assets"));
        }
        else
        {
            CopyDirectory(source, target);
        }
        var settingsFile = Path.Combine(source, "misg.settings");
        if (File.Exists(settingsFile))
        {
            var oldDataRoot = File.ReadAllText(settingsFile).Trim();
            var oldData = Path.Combine(oldDataRoot, "data");
            if (!Directory.Exists(oldData))
                oldData = Path.Combine(source, "data");
            if (Directory.Exists(oldData) && !string.Equals(Path.GetFullPath(oldData), Path.GetFullPath(Path.Combine(source, "data")), StringComparison.OrdinalIgnoreCase))
                CopyDirectory(oldData, Path.Combine(target, "data"));
        }
        File.WriteAllText(Path.Combine(target, "MISG-PORTABLE.ID"), "MISG Minecraft Server Portable");
        File.WriteAllText(Path.Combine(target, "misg.settings"), target);
        if (createShortcuts)
            CreateLaunchers(target, webOnly);
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var directory in Directory.EnumerateDirectories(source, "*", SearchOption.TopDirectoryOnly))
        {
            var name = Path.GetFileName(directory);
            if (name.Equals(".git", StringComparison.OrdinalIgnoreCase))
                continue;
            CopyDirectory(directory, Path.Combine(destination, name));
        }

        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.TopDirectoryOnly))
        {
            var name = Path.GetFileName(file);
            var targetFile = Path.Combine(destination, name);
            File.Copy(file, targetFile, true);
            if (new FileInfo(file).Length != new FileInfo(targetFile).Length)
                throw new IOException("A copied file did not pass the size verification: " + name);
        }
    }

    private static void CreateLaunchers(string installDirectory, bool webOnly = false)
    {
        var executable = Path.Combine(installDirectory, webOnly ? "MISG.WebHost.exe" : "MISG.Host.exe");
        var iconPath = Path.Combine(installDirectory, "Assets", "logo.ico");
        var iconLocation = File.Exists(iconPath) ? iconPath : executable;
        if (!File.Exists(executable))
            throw new FileNotFoundException("MISG executable was not found for shortcut creation.", executable);

        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        Directory.CreateDirectory(desktop);

        var desktopShortcut = Path.Combine(desktop, "MISG.lnk");
        var legacyShortcuts = new[]
        {
            Path.Combine(desktop, "MISG Web Dashboard.lnk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "MISG.lnk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "MISG Web Dashboard.lnk"),
            Path.Combine(installDirectory, "MISG.lnk"),
            Path.Combine(installDirectory, "MISG Web Dashboard.lnk")
        };

        foreach (var shortcut in legacyShortcuts)
        {
            if (File.Exists(shortcut))
                File.Delete(shortcut);
        }

        TryCreateWindowsShortcut(desktopShortcut, executable, installDirectory, iconLocation, "");
    }

    private static void TryCreateWindowsShortcut(string shortcutPath, string executablePath, string workingDirectory, string iconPath, string arguments)
    {
        try
        {
            CreateWindowsShortcut(shortcutPath, executablePath, workingDirectory, iconPath, arguments);
        }
        catch
        {
        }
    }

    private static void CreateWindowsShortcut(string shortcutPath, string executablePath, string workingDirectory, string iconPath, string arguments)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType is null)
            return;
        var shell = Activator.CreateInstance(shellType);
        if (shell is null)
            return;
        try
        {
            dynamic shortcut = shell.GetType().InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath })!;
            shortcut.TargetPath = executablePath;
            shortcut.Arguments = arguments;
            shortcut.WorkingDirectory = workingDirectory;
            shortcut.IconLocation = iconPath;
            shortcut.Description = arguments.Length > 0 ? "Open the MISG Web Dashboard" : "Launch MISG from its selected storage folder";
            shortcut.Save();
        }
        finally
        {
            Marshal.FinalReleaseComObject(shell);
        }
    }
}
