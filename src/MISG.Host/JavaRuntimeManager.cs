using System.IO.Compression;
using System.Net.Http;

namespace MISG.Host;

public static class JavaRuntimeManager
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromMinutes(10) };

    public static int GetRequiredMajor(string minecraftVersion)
    {
        var parts = minecraftVersion.Split('.');
        if (parts.Length < 2 || !int.TryParse(parts[0], out var major) || !int.TryParse(parts[1], out var minor))
            throw new InvalidOperationException("Select a valid Minecraft release.");

        if (major >= 26)
            return 25;
        if (major != 1)
            throw new InvalidOperationException("The Java requirement for this Minecraft version is not known.");

        if (minor >= 20)
        {
            if (minor > 20 || (parts.Length > 2 && int.TryParse(parts[2], out var patch) && patch >= 5))
                return 21;
            return 17;
        }

        if (minor >= 18)
            return 17;
        if (minor == 17)
            return 16;
        return 8;
    }

    public static async Task<string> EnsureRuntimeAsync(int major, Action<string>? progress = null)
    {
        var runtimeRoot = Path.Combine(PortablePaths.Root, "data", "runtimes", $"temurin-{major}-windows-x64");
        var javaPath = Path.Combine(runtimeRoot, "bin", "java.exe");
        if (File.Exists(javaPath))
            return javaPath;

        var runtimesDirectory = Path.Combine(PortablePaths.Root, "data", "runtimes");
        Directory.CreateDirectory(runtimesDirectory);
        var archivePath = Path.Combine(Path.GetTempPath(), $"misg-temurin-{major}-{Guid.NewGuid():N}.zip");
        var extractPath = Path.Combine(runtimesDirectory, $".misg-java-extract-{Guid.NewGuid():N}");
        var url = $"https://api.adoptium.net/v3/binary/latest/{major}/ga/windows/x64/jre/hotspot/normal/eclipse";

        try
        {
            progress?.Invoke($"Downloading portable Java {major} runtime...");
            using (var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                await using var input = await response.Content.ReadAsStreamAsync();
                await using var output = new FileStream(archivePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                await input.CopyToAsync(output);
            }

            progress?.Invoke("Extracting Java runtime to the selected drive...");
            ZipFile.ExtractToDirectory(archivePath, extractPath);
            var extractedJava = Directory.GetFiles(extractPath, "java.exe", SearchOption.AllDirectories)
                .FirstOrDefault(path => string.Equals(Path.GetFileName(Path.GetDirectoryName(path)), "bin", StringComparison.OrdinalIgnoreCase));

            if (extractedJava is null)
                throw new InvalidDataException("The downloaded Java runtime did not contain bin\\java.exe.");

            var extractedRoot = Directory.GetParent(Path.GetDirectoryName(extractedJava)!)!.FullName;
            if (Directory.Exists(runtimeRoot))
                Directory.Delete(runtimeRoot, true);
            Directory.Move(extractedRoot, runtimeRoot);

            if (!File.Exists(javaPath))
                throw new InvalidDataException("Java runtime installation did not complete.");

            progress?.Invoke($"Java {major} is ready.");
            return javaPath;
        }
        finally
        {
            if (File.Exists(archivePath))
                File.Delete(archivePath);
            if (Directory.Exists(extractPath))
                Directory.Delete(extractPath, true);
        }
    }
}
