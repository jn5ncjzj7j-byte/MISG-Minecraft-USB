using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;

namespace MISG.Host;

public static class CrossplayInstaller
{
    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(8) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MISG-Minecraft-USB/1.0");
        return client;
    }

    public static async Task InstallAsync(string serverDirectory, string software, string minecraftVersion, Action<string>? progress = null, CancellationToken cancellationToken = default)
    {
        var fabric = software.Equals("Fabric", StringComparison.OrdinalIgnoreCase);
        if (!fabric && !software.Equals("Paper", StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException("Automatic Geyser crossplay setup supports Paper and Fabric.");

        var folder = Path.Combine(serverDirectory, fabric ? "mods" : "plugins");
        Directory.CreateDirectory(folder);
        var platform = fabric ? "fabric" : "spigot";

        progress?.Invoke("Downloading the official Geyser " + (fabric ? "Fabric mod" : "Paper plugin") + "...");
        await DownloadJarAsync($"https://download.geysermc.org/v2/projects/geyser/versions/latest/builds/latest/downloads/{platform}", Path.Combine(folder, fabric ? "Geyser-Fabric.jar" : "Geyser-Spigot.jar"), cancellationToken);

        progress?.Invoke("Downloading the official Floodgate " + (fabric ? "Fabric mod" : "Paper plugin") + "...");
        await DownloadJarAsync($"https://download.geysermc.org/v2/projects/floodgate/versions/latest/builds/latest/downloads/{platform}", Path.Combine(folder, fabric ? "floodgate-fabric.jar" : "floodgate-spigot.jar"), cancellationToken);

        if (fabric)
        {
            progress?.Invoke("Finding Fabric API for Minecraft " + minecraftVersion + "...");
            var encodedVersions = Uri.EscapeDataString("[\"" + minecraftVersion + "\"]");
            var encodedLoaders = Uri.EscapeDataString("[\"fabric\"]");
            using var response = await Client.GetAsync($"https://api.modrinth.com/v2/project/P7dR8mSH/version?game_versions={encodedVersions}&loaders={encodedLoaders}", cancellationToken);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var version = document.RootElement.EnumerateArray().FirstOrDefault();
            if (version.ValueKind == JsonValueKind.Undefined)
                throw new InvalidOperationException("No Fabric API build was found for Minecraft " + minecraftVersion + ".");
            var file = version.GetProperty("files").EnumerateArray()
                .FirstOrDefault(item => item.TryGetProperty("primary", out var primary) && primary.GetBoolean());
            if (file.ValueKind == JsonValueKind.Undefined)
                file = version.GetProperty("files").EnumerateArray().FirstOrDefault();
            if (file.ValueKind == JsonValueKind.Undefined)
                throw new InvalidDataException("Modrinth did not provide a Fabric API download.");
            var url = file.GetProperty("url").GetString();
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.Host != "cdn.modrinth.com")
                throw new InvalidDataException("Modrinth returned an invalid Fabric API download URL.");
            progress?.Invoke("Downloading Fabric API...");
            await DownloadJarAsync(uri.ToString(), Path.Combine(folder, "fabric-api.jar"), cancellationToken);
        }

        var geyserConfig = fabric
            ? Path.Combine(serverDirectory, "config", "Geyser-Fabric", "config.yml")
            : Path.Combine(serverDirectory, "plugins", "Geyser-Spigot", "config.yml");
        Directory.CreateDirectory(Path.GetDirectoryName(geyserConfig)!);
        if (!File.Exists(geyserConfig))
            await File.WriteAllTextAsync(geyserConfig, "bedrock:\n  address: 0.0.0.0\n  port: 19132\nremote:\n  auth-type: floodgate\n", cancellationToken);
        else
            await SetFloodgateAuthenticationAsync(geyserConfig, cancellationToken);

        progress?.Invoke("Geyser, Floodgate, and required platform files are installed.");
    }

    private static async Task SetFloodgateAuthenticationAsync(string configPath, CancellationToken cancellationToken)
    {
        var lines = (await File.ReadAllLinesAsync(configPath, cancellationToken)).ToList();
        var remoteIndex = lines.FindIndex(line => line.Trim().Equals("remote:", StringComparison.Ordinal));
        if (remoteIndex < 0)
        {
            lines.Add("remote:");
            lines.Add("  auth-type: floodgate");
        }
        else
        {
            var end = lines.FindIndex(remoteIndex + 1, line => line.Length > 0 && !char.IsWhiteSpace(line[0]));
            if (end < 0)
                end = lines.Count;
            var authIndex = -1;
            for (var i = remoteIndex + 1; i < end; i++)
            {
                if (lines[i].TrimStart().StartsWith("auth-type:", StringComparison.Ordinal))
                {
                    authIndex = i;
                    break;
                }
            }
            if (authIndex >= 0)
                lines[authIndex] = "  auth-type: floodgate";
            else
                lines.Insert(remoteIndex + 1, "  auth-type: floodgate");
        }
        await File.WriteAllLinesAsync(configPath, lines, cancellationToken);
    }

    private static async Task DownloadJarAsync(string url, string destination, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidDataException("The official download service returned an invalid HTTPS URL.");

        var temporary = destination + ".download";
        try
        {
            using var response = await Client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                await input.CopyToAsync(output, cancellationToken);

            var info = new FileInfo(temporary);
            if (info.Length < 64 * 1024)
                throw new InvalidDataException("A downloaded crossplay component was unexpectedly small.");
            await using (var stream = File.OpenRead(temporary))
            {
                var signature = new byte[4];
                var read = await stream.ReadAsync(signature, cancellationToken);
                if (read < 4 || signature[0] != 0x50 || signature[1] != 0x4B)
                    throw new InvalidDataException("A downloaded crossplay component was not a valid JAR archive.");
            }
            File.Move(temporary, destination, true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }
}
