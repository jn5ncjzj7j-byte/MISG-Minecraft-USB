using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace MISG.Host;

public static class PortableRepairService
{
    private const string Repository = "jn5ncjzj7j-byte/MISG-Minecraft-USB";
    private const string PackageName = "MISG-Minecraft-USB-Windows-x64.zip";
    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MISG-Minecraft-USB/1.0");
        return client;
    }

    public static async Task RepairFromLatestReleaseAsync(string installationDirectory, Action<string>? progress = null, CancellationToken cancellationToken = default)
    {
        installationDirectory = Path.GetFullPath(installationDirectory);
        if (!File.Exists(Path.Combine(installationDirectory, "MISG-PORTABLE.ID")))
            throw new DirectoryNotFoundException("Choose an existing MISG USB installation folder.");

        var runningPath = Process.GetCurrentProcess().MainModule?.FileName;
        if (!string.IsNullOrWhiteSpace(runningPath) &&
            string.Equals(Path.GetDirectoryName(Path.GetFullPath(runningPath)), installationDirectory, StringComparison.OrdinalIgnoreCase) &&
            Path.GetFileName(runningPath).Equals("MISG.Host.exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("MISG Server Host is currently running from this USB. Close it, then open MISG.Setup.exe from the USB and run Repair / Update.");

        var work = Path.Combine(Path.GetTempPath(), "MISG-Repair-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        var archive = Path.Combine(work, PackageName);
        var checksumFile = Path.Combine(work, "SHA256SUMS.txt");
        var extract = Path.Combine(work, "package");

        try
        {
            progress?.Invoke("Checking the latest official MISG release...");
            using var releaseResponse = await Client.GetAsync($"https://api.github.com/repos/{Repository}/releases/latest", cancellationToken);
            releaseResponse.EnsureSuccessStatusCode();
            using var release = JsonDocument.Parse(await releaseResponse.Content.ReadAsStringAsync(cancellationToken));
            var assets = release.RootElement.GetProperty("assets").EnumerateArray().ToList();
            var packageAsset = assets.FirstOrDefault(asset => asset.GetProperty("name").GetString() == PackageName);
            var checksumAsset = assets.FirstOrDefault(asset => asset.GetProperty("name").GetString() == "SHA256SUMS.txt");
            if (packageAsset.ValueKind == JsonValueKind.Undefined || checksumAsset.ValueKind == JsonValueKind.Undefined)
                throw new InvalidDataException("The latest MISG release does not contain its package and SHA-256 checksum. Publish a tagged release first.");

            var packageUrl = GetReleaseAssetUrl(packageAsset);
            var checksumUrl = GetReleaseAssetUrl(checksumAsset);
            progress?.Invoke("Downloading the verified MISG package...");
            await DownloadAsync(packageUrl, archive, cancellationToken);
            await DownloadAsync(checksumUrl, checksumFile, cancellationToken);

            var checksumLine = (await File.ReadAllLinesAsync(checksumFile, cancellationToken))
                .FirstOrDefault(line => line.EndsWith("  " + PackageName, StringComparison.Ordinal));
            var expectedHash = checksumLine?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (string.IsNullOrWhiteSpace(expectedHash) || expectedHash.Length != 64)
                throw new InvalidDataException("The release checksum file is missing a valid package checksum.");

            await using (var stream = File.OpenRead(archive))
            {
                var actualHash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken)).ToLowerInvariant();
                if (!CryptographicOperations.FixedTimeEquals(
                    Convert.FromHexString(actualHash),
                    Convert.FromHexString(expectedHash)))
                    throw new InvalidDataException("MISG package verification failed. No installation files were changed.");
            }

            progress?.Invoke("Checking package contents...");
            Directory.CreateDirectory(extract);
            ZipFile.ExtractToDirectory(archive, extract);
            if (!File.Exists(Path.Combine(extract, "MISG.Host.exe")) ||
                !File.Exists(Path.Combine(extract, "MISG.Setup.exe")))
                throw new InvalidDataException("The verified package is missing a required MISG executable.");

            progress?.Invoke("Repairing MISG application files and preserving server data...");
            CopyPackage(extract, installationDirectory, runningPath);
            File.WriteAllText(Path.Combine(installationDirectory, "MISG-PORTABLE.ID"), "MISG Minecraft Server USB");
            File.WriteAllText(Path.Combine(installationDirectory, "misg.settings"), installationDirectory);

            if (!File.Exists(Path.Combine(installationDirectory, "MISG.Host.exe")))
                throw new FileNotFoundException("MISG Server Host was not present after repair.");

            progress?.Invoke("MISG repair completed. Existing worlds, profiles, runtimes, tools, and backups were preserved.");
        }
        finally
        {
            if (Directory.Exists(work))
                Directory.Delete(work, true);
        }
    }

    private static string GetReleaseAssetUrl(JsonElement asset)
    {
        var value = asset.GetProperty("browser_download_url").GetString();
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            uri.Host != "github.com")
            throw new InvalidDataException("GitHub returned an invalid release asset URL.");
        return uri.ToString();
    }

    private static async Task DownloadAsync(string url, string destination, CancellationToken cancellationToken)
    {
        using var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await input.CopyToAsync(output, cancellationToken);
    }

    private static void CopyPackage(string source, string destination, string? runningPath)
    {
        Directory.CreateDirectory(destination);
        foreach (var directory in Directory.EnumerateDirectories(source))
        {
            var name = Path.GetFileName(directory);
            if (name.Equals("data", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("tools", StringComparison.OrdinalIgnoreCase))
                continue;
            CopyDirectory(directory, Path.Combine(destination, name), runningPath);
        }

        foreach (var file in Directory.EnumerateFiles(source))
        {
            var name = Path.GetFileName(file);
            var target = Path.Combine(destination, name);
            if (!string.IsNullOrWhiteSpace(runningPath) &&
                string.Equals(Path.GetFullPath(target), Path.GetFullPath(runningPath), StringComparison.OrdinalIgnoreCase))
                continue;
            File.Copy(file, target, true);
            if (new FileInfo(file).Length != new FileInfo(target).Length)
                throw new IOException("A repaired file failed verification: " + name);
        }
    }

    private static void CopyDirectory(string source, string destination, string? runningPath)
    {
        Directory.CreateDirectory(destination);
        foreach (var directory in Directory.EnumerateDirectories(source))
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)), runningPath);
        foreach (var file in Directory.EnumerateFiles(source))
        {
            var target = Path.Combine(destination, Path.GetFileName(file));
            if (!string.IsNullOrWhiteSpace(runningPath) &&
                string.Equals(Path.GetFullPath(target), Path.GetFullPath(runningPath), StringComparison.OrdinalIgnoreCase))
                continue;
            File.Copy(file, target, true);
            if (new FileInfo(file).Length != new FileInfo(target).Length)
                throw new IOException("A repaired file failed verification: " + Path.GetFileName(file));
        }
    }
}
