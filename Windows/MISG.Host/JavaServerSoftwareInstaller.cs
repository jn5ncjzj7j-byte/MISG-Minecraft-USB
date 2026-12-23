using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Xml.Linq;

namespace MISG.Host;

public sealed record ServerInstallResult(string? JarPath, string? ArgumentsFileRelativePath);

public static class JavaServerSoftwareInstaller
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromMinutes(20) };

    public static async Task<ServerInstallResult> InstallAsync(string software, string minecraftVersion, string javaExecutable, string stagingDirectory, Action<string>? progress = null, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(stagingDirectory);
        if (software.Equals("Forge", StringComparison.OrdinalIgnoreCase))
            return await InstallForgeAsync(minecraftVersion, javaExecutable, stagingDirectory, progress, cancellationToken);
        if (software.Equals("NeoForge", StringComparison.OrdinalIgnoreCase))
            return await InstallNeoForgeAsync(minecraftVersion, javaExecutable, stagingDirectory, progress, cancellationToken);
        if (software.Equals("Spigot", StringComparison.OrdinalIgnoreCase))
            return await InstallSpigotAsync(minecraftVersion, javaExecutable, stagingDirectory, progress, cancellationToken);
        throw new NotSupportedException("This server software installer is not supported.");
    }

    private static async Task<ServerInstallResult> InstallForgeAsync(string minecraftVersion, string javaExecutable, string stagingDirectory, Action<string>? progress, CancellationToken cancellationToken)
    {
        progress?.Invoke("Finding the recommended Forge build for Minecraft " + minecraftVersion + "...");
        using var response = await Client.GetAsync("https://files.minecraftforge.net/net/minecraftforge/forge/promotions_slim.json", cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var promos = document.RootElement.GetProperty("promos");
        var build = GetPromotion(promos, minecraftVersion + "-recommended") ?? GetPromotion(promos, minecraftVersion + "-latest");
        if (string.IsNullOrWhiteSpace(build))
            throw new InvalidOperationException("Forge does not publish a recommended or latest build for Minecraft " + minecraftVersion + ".");
        var fullVersion = minecraftVersion + "-" + build;
        var url = "https://maven.minecraftforge.net/net/minecraftforge/forge/" + fullVersion + "/forge-" + fullVersion + "-installer.jar";
        var installer = Path.Combine(stagingDirectory, "forge-installer.jar");
        await DownloadAsync(url, installer, progress, cancellationToken);
        await RunInstallerAsync(javaExecutable, installer, stagingDirectory, progress, cancellationToken);
        var argumentsFile = Directory.EnumerateFiles(stagingDirectory, "win_args.txt", SearchOption.AllDirectories)
            .FirstOrDefault(path => path.Contains(Path.Combine("net", "minecraftforge", "forge"), StringComparison.OrdinalIgnoreCase));
        if (argumentsFile is null)
            throw new InvalidDataException("Forge installer finished but did not create its Windows server argument file.");
        return new ServerInstallResult(null, Path.GetRelativePath(stagingDirectory, argumentsFile));
    }

    private static async Task<ServerInstallResult> InstallNeoForgeAsync(string minecraftVersion, string javaExecutable, string stagingDirectory, Action<string>? progress, CancellationToken cancellationToken)
    {
        var parts = minecraftVersion.Split('.');
        if (parts.Length < 3 || !parts[0].Equals("1", StringComparison.Ordinal))
            throw new InvalidOperationException("NeoForge version mapping is not available for Minecraft " + minecraftVersion + ".");
        var prefix = parts[1] + "." + parts[2] + ".";
        progress?.Invoke("Finding the latest compatible NeoForge build...");
        using var response = await Client.GetAsync("https://maven.neoforged.net/releases/net/neoforged/neoforge/maven-metadata.xml", cancellationToken);
        response.EnsureSuccessStatusCode();
        var xml = XDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var version = xml.Descendants("version").Select(element => element.Value)
            .Where(value => value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
            .LastOrDefault();
        if (string.IsNullOrWhiteSpace(version))
            throw new InvalidOperationException("NeoForge does not publish a build mapped to Minecraft " + minecraftVersion + ".");
        var url = "https://maven.neoforged.net/releases/net/neoforged/neoforge/" + version + "/neoforge-" + version + "-installer.jar";
        var installer = Path.Combine(stagingDirectory, "neoforge-installer.jar");
        await DownloadAsync(url, installer, progress, cancellationToken);
        await RunInstallerAsync(javaExecutable, installer, stagingDirectory, progress, cancellationToken);
        var argumentsFile = Directory.EnumerateFiles(stagingDirectory, "win_args.txt", SearchOption.AllDirectories)
            .FirstOrDefault(path => path.Contains(Path.Combine("net", "neoforged", "neoforge"), StringComparison.OrdinalIgnoreCase));
        if (argumentsFile is null)
            throw new InvalidDataException("NeoForge installer finished but did not create its Windows server argument file.");
        return new ServerInstallResult(null, Path.GetRelativePath(stagingDirectory, argumentsFile));
    }

    private static async Task<ServerInstallResult> InstallSpigotAsync(string minecraftVersion, string javaExecutable, string stagingDirectory, Action<string>? progress, CancellationToken cancellationToken)
    {
        progress?.Invoke("Checking whether Git is installed for Spigot BuildTools...");
        var git = new ProcessStartInfo { FileName = "git", Arguments = "--version", UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        try
        {
            using var gitProcess = Process.Start(git) ?? throw new InvalidOperationException("Git could not be started.");
            await gitProcess.WaitForExitAsync(cancellationToken);
            if (gitProcess.ExitCode != 0)
                throw new InvalidOperationException("Git is required by Spigot BuildTools. Install Git for Windows and try again.");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new InvalidOperationException("Git for Windows is required by Spigot BuildTools. Install Git and try again.");
        }

        var buildTools = Path.Combine(stagingDirectory, "BuildTools.jar");
        await DownloadAsync("https://hub.spigotmc.org/jenkins/job/BuildTools/lastSuccessfulBuild/artifact/target/BuildTools.jar", buildTools, progress, cancellationToken);
        progress?.Invoke("Building Spigot " + minecraftVersion + ". This can take several minutes...");
        await RunProcessAsync(javaExecutable, new[] { "-jar", buildTools, "--rev", minecraftVersion }, stagingDirectory, progress, cancellationToken);
        var jar = Directory.EnumerateFiles(stagingDirectory, "spigot-" + minecraftVersion + ".jar", SearchOption.AllDirectories).FirstOrDefault()
            ?? Directory.EnumerateFiles(stagingDirectory, "spigot.jar", SearchOption.AllDirectories).FirstOrDefault();
        if (jar is null)
            throw new InvalidDataException("Spigot BuildTools completed without producing a server JAR.");
        return new ServerInstallResult(jar, null);
    }

    private static string? GetPromotion(JsonElement promos, string key)
    {
        return promos.TryGetProperty(key, out var value) ? value.GetString() : null;
    }

    private static async Task DownloadAsync(string url, string destination, Action<string>? progress, CancellationToken cancellationToken)
    {
        progress?.Invoke("Downloading " + Path.GetFileName(destination) + "...");
        using var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None);
        await input.CopyToAsync(output, cancellationToken);
        if (new FileInfo(destination).Length < 4096)
            throw new InvalidDataException("The downloaded installer is unexpectedly small.");
    }

    private static async Task RunInstallerAsync(string javaExecutable, string installer, string workingDirectory, Action<string>? progress, CancellationToken cancellationToken)
    {
        progress?.Invoke("Running the server installer...");
        await RunProcessAsync(javaExecutable, new[] { "-jar", installer, "--installServer" }, workingDirectory, progress, cancellationToken);
    }

    private static async Task RunProcessAsync(string executable, IEnumerable<string> arguments, string workingDirectory, Action<string>? progress, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        using var process = new Process { StartInfo = start };
        process.OutputDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) progress?.Invoke(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) progress?.Invoke(e.Data); };
        if (!process.Start())
            throw new InvalidOperationException("The server software installer could not be started.");
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        await process.WaitForExitAsync(cancellationToken);
        if (process.ExitCode != 0)
            throw new InvalidOperationException("The server software installer exited with code " + process.ExitCode + ".");
    }
}
