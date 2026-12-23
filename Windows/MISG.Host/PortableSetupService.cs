using System.Runtime.InteropServices;

namespace MISG.Host;

public static class PortableSetupService
{
    public static string InstallTo(string destination, bool createShortcuts)
    {
        if (string.IsNullOrWhiteSpace(destination))
            throw new ArgumentException("Choose a USB destination.", nameof(destination));

        var source = Path.GetFullPath(AppContext.BaseDirectory);
        var target = Path.GetFullPath(Path.Combine(destination, "MISG"));
        if (target.StartsWith(source, StringComparison.OrdinalIgnoreCase) ||
            source.StartsWith(target, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a different USB folder. The source and destination cannot overlap.");

        Directory.CreateDirectory(target);
        CopyDirectory(source, target);
        var settingsFile = Path.Combine(source, "misg.settings");
        var dataRoot = File.Exists(settingsFile) ? File.ReadAllText(settingsFile).Trim() : PortablePaths.Root;
        var dataSource = Path.Combine(dataRoot, "data");
        if (!Directory.Exists(dataSource))
            dataSource = Path.Combine(source, "data");
        if (Directory.Exists(dataSource) && !string.Equals(Path.GetFullPath(dataSource), Path.GetFullPath(Path.Combine(target, "data")), StringComparison.OrdinalIgnoreCase))
            CopyDirectory(dataSource, Path.Combine(target, "data"));
        File.WriteAllText(Path.Combine(target, "MISG-PORTABLE.ID"), "MISG Minecraft Server USB");
        File.WriteAllText(Path.Combine(target, "misg.settings"), target);
        if (createShortcuts)
            CreateLaunchers(target);

        var executable = Path.Combine(target, "MISG.Host.exe");
        if (!File.Exists(executable))
            throw new FileNotFoundException("MISG executable was not copied to the USB.", executable);

        return executable;
    }

    public static void CopyUsbToUsb(string source, string destination, bool createShortcuts)
    {
        source = Path.GetFullPath(source);
        destination = Path.GetFullPath(destination);
        var target = Path.GetFullPath(Path.Combine(destination, "MISG"));
        if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase) ||
            target.StartsWith(source + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            source.StartsWith(target + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose two different USB locations.");

        if (!File.Exists(Path.Combine(source, "MISG-PORTABLE.ID")) &&
            !File.Exists(Path.Combine(source, "MISG.Host.exe")))
            throw new DirectoryNotFoundException("The source folder does not contain a MISG installation.");

        Directory.CreateDirectory(target);
        CopyDirectory(source, target);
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
        File.WriteAllText(Path.Combine(target, "MISG-PORTABLE.ID"), "MISG Minecraft Server USB");
        File.WriteAllText(Path.Combine(target, "misg.settings"), target);
        if (createShortcuts)
            CreateLaunchers(target);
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

    private static void CreateLaunchers(string installDirectory)
    {
        var usbLauncher = Path.Combine(installDirectory, "Start-MISG.cmd");
        File.WriteAllText(usbLauncher, "@echo off\r\nstart \"\" \"%~dp0MISG.Host.exe\"\r\n");

        TryCreateWindowsShortcut(Path.Combine(installDirectory, "MISG USB.lnk"), usbLauncher, installDirectory);
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var startMenu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        var launcherBody = "@echo off\r\nset \"MISG_EXE=\"\r\nfor %%D in (A B C D E F G H I J K L M N O P Q R S T U V W X Y Z) do if exist \"%%D:\\MISG\\MISG-PORTABLE.ID\" set \"MISG_EXE=%%D:\\MISG\\MISG.Host.exe\"\r\nif not defined MISG_EXE (echo MISG USB was not found. Connect the USB drive and try again. & pause & exit /b 1)\r\nstart \"\" \"%MISG_EXE%\"\r\n";
        Directory.CreateDirectory(desktop);
        Directory.CreateDirectory(startMenu);
        var desktopLauncher = Path.Combine(desktop, "MISG USB.cmd");
        var startMenuLauncher = Path.Combine(startMenu, "MISG USB.cmd");
        File.WriteAllText(desktopLauncher, launcherBody);
        File.WriteAllText(startMenuLauncher, launcherBody);
        TryCreateWindowsShortcut(Path.Combine(desktop, "MISG USB.lnk"), desktopLauncher, desktop);
        TryCreateWindowsShortcut(Path.Combine(startMenu, "MISG USB.lnk"), startMenuLauncher, startMenu);
    }

    private static void TryCreateWindowsShortcut(string shortcutPath, string launcherPath, string workingDirectory)
    {
        try
        {
            CreateWindowsShortcut(shortcutPath, launcherPath, workingDirectory);
        }
        catch
        {
        }
    }

    private static void CreateWindowsShortcut(string shortcutPath, string launcherPath, string workingDirectory)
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
            shortcut.TargetPath = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe";
            shortcut.Arguments = "/c \"" + launcherPath + "\"";
            shortcut.WorkingDirectory = workingDirectory;
            shortcut.Description = "Launch MISG from its USB drive";
            shortcut.Save();
        }
        finally
        {
            Marshal.FinalReleaseComObject(shell);
        }
    }
}
