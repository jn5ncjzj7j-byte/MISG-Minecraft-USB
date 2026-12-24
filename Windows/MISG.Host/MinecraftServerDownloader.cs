using System.Net.Http.Headers;
using System.Text.Json;

namespace MISG.Host;

public sealed record MinecraftRelease(string Id, string Url);

public static class MinecraftServerDownloader
{
    private const string ManifestUrl = "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json";
    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "MISG-Minecraft-USB/1.0 (https://github.com/jn5ncjzj7j-byte/MISG-Minecraft-USB)");
        return client;
    }

    public static async Task<IReadOnlyList<MinecraftRelease>> GetReleasesAsync(CancellationToken cancellationToken = default)
    {
        using var response = await Client.GetAsync(ManifestUrl, cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var releases = new List<MinecraftRelease>();
        foreach (var item in document.RootElement.GetProperty("versions").EnumerateArray())
        {
            if (item.GetProperty("type").GetString() != "release")
                continue;
            releases.Add(new MinecraftRelease(
                item.GetProperty("id").GetString() ?? "",
                item.GetProperty("url").GetString() ?? ""));
        }
        return releases.Where(item => item.Id.Length > 0 && item.Url.Length > 0).ToList();
    }

    public static async Task<int> GetRequiredJavaMajorAsync(string version, CancellationToken cancellationToken = default)
    {
        var release = await FindReleaseAsync(version, cancellationToken);
        using var response = await Client.GetAsync(release.Url, cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        if (document.RootElement.TryGetProperty("javaVersion", out var javaVersion) &&
            javaVersion.TryGetProperty("majorVersion", out var major))
            return major.GetInt32();
        return JavaRuntimeManager.GetRequiredMajor(version);
    }

    public static async Task<string> DownloadAsync(string version, string software, string destination, Action<string>? progress = null, CancellationToken cancellationToken = default)
    {
        var release = await FindReleaseAsync(version, cancellationToken);
        using var metadataResponse = await Client.GetAsync(release.Url, cancellationToken);
        metadataResponse.EnsureSuccessStatusCode();
        using var metadata = JsonDocument.Parse(await metadataResponse.Content.ReadAsStringAsync(cancellationToken));
        var javaMajor = metadata.RootElement.TryGetProperty("javaVersion", out var javaVersion) &&
            javaVersion.TryGetProperty("majorVersion", out var major)
                ? major.GetInt32()
                : JavaRuntimeManager.GetRequiredMajor(version);

        string downloadUrl;
        string? expectedSha1 = null;
        if (software.Equals("Vanilla", StringComparison.OrdinalIgnoreCase))
        {
            var server = metadata.RootElement.GetProperty("downloads").GetProperty("server");
            downloadUrl = server.GetProperty("url").GetString()
                ?? throw new InvalidDataException("Mojang did not provide a server download for this version.");
            if (server.TryGetProperty("sha1", out var sha1Element))
                expectedSha1 = sha1Element.GetString();
        }
        else if (software.Equals("Paper", StringComparison.OrdinalIgnoreCase))
        {
            downloadUrl = await GetPaperDownloadUrlAsync(version, cancellationToken);
        }
        else if (software.Equals("Fabric", StringComparison.OrdinalIgnoreCase))
        {
            downloadUrl = await GetFabricDownloadUrlAsync(version, cancellationToken);
        }
        else if (software.Equals("Purpur", StringComparison.OrdinalIgnoreCase))
        {
            downloadUrl = "https://api.purpurmc.org/v2/purpur/" + Uri.EscapeDataString(version) + "/latest/download";
        }
        else
        {
            throw new NotSupportedException($"Automatic downloads for {software} are not available yet.");
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(destination))
            ?? throw new InvalidOperationException("The destination folder could not be determined.");
        Directory.CreateDirectory(directory);
        var temporary = destination + ".download";
        const int maxAttempts = 3;
        Exception? lastFailure = null;

        try
        {
            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    progress?.Invoke(attempt == 1
                        ? $"Downloading {software} for Minecraft {version}..."
                        : $"Retrying {software} download (attempt {attempt} of {maxAttempts})...");

                    string contentType;
                    using (var response = await Client.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
                    {
                        response.EnsureSuccessStatusCode();
                        contentType = response.Content.Headers.ContentType?.MediaType ?? "unknown";
                        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
                        await using var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None);
                        await input.CopyToAsync(output, cancellationToken);
                    }

                    var fileInfo = new FileInfo(temporary);
                    if (fileInfo.Length < 64 * 1024)
                    {
                        var preview = await File.ReadAllTextAsync(temporary, cancellationToken);
                        preview = preview.Length > 240 ? preview[..240] : preview;
                        throw new InvalidDataException($"The server download was only {fileInfo.Length:N0} bytes. The source may have returned an error page instead of a JAR. Content type: {contentType}. Details: {preview}");
                    }

                    await using (var validation = new FileStream(temporary, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        var signature = new byte[4];
                        var read = await validation.ReadAsync(signature, cancellationToken);
                        if (read < 4 || signature[0] != 0x50 || signature[1] != 0x4B ||
                            !((signature[2] == 0x03 && signature[3] == 0x04) ||
                              (signature[2] == 0x05 && signature[3] == 0x06) ||
                              (signature[2] == 0x07 && signature[3] == 0x08)))
                            throw new InvalidDataException($"The downloaded file is not a valid Java server JAR. Received {fileInfo.Length:N0} bytes.");
                    }

                    if (!string.IsNullOrWhiteSpace(expectedSha1))
                    {
                        string actualSha1;
                        await using (var hashStream = File.OpenRead(temporary))
                            actualSha1 = Convert.ToHexString(await System.Security.Cryptography.SHA1.HashDataAsync(hashStream, cancellationToken)).ToLowerInvariant();

                        if (!actualSha1.Equals(expectedSha1, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("The downloaded server JAR did not match Mojang's published SHA-1 checksum.");

                        progress?.Invoke("Checksum verified against Mojang's published SHA-1.");
                    }

                    File.Move(temporary, destination, true);
                    progress?.Invoke($"Downloaded {software} for Minecraft {version}. Java {javaMajor} is required.");
                    return destination;
                }
                catch (Exception ex) when (ex is not OperationCanceledException && attempt < maxAttempts)
                {
                    lastFailure = ex;
                    if (File.Exists(temporary))
                        File.Delete(temporary);
                    var delaySeconds = Math.Pow(2, attempt);
                    progress?.Invoke($"Download attempt {attempt} failed: {ex.Message}. Retrying in {delaySeconds:N0}s...");
                    await Task.Delay(TimeSpan.FromSeconds(delaySeconds), cancellationToken);
                }
            }

            throw lastFailure ?? new InvalidOperationException("The download failed after multiple attempts.");
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    private static async Task<MinecraftRelease> FindReleaseAsync(string version, CancellationToken cancellationToken)
    {
        var releases = await GetReleasesAsync(cancellationToken);
        return releases.FirstOrDefault(item => item.Id.Equals(version, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Minecraft release {version} was not found in Mojang's official version list.");
    }

    private static async Task<string> GetPaperDownloadUrlAsync(string version, CancellationToken cancellationToken)
    {
        using var response = await Client.GetAsync($"https://fill.papermc.io/v3/projects/paper/versions/{Uri.EscapeDataString(version)}/builds", cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        foreach (var build in document.RootElement.EnumerateArray())
        {
            if (build.TryGetProperty("channel", out var channel) && channel.GetString() == "STABLE" &&
                build.TryGetProperty("downloads", out var downloads) &&
                downloads.TryGetProperty("server:default", out var server) &&
                server.TryGetProperty("url", out var url))
                return url.GetString() ?? throw new InvalidDataException("Paper did not provide a download URL.");
        }
        throw new InvalidOperationException($"No stable Paper build is available for Minecraft {version}.");
    }

    private static async Task<string> GetFabricDownloadUrlAsync(string version, CancellationToken cancellationToken)
    {
        using var loaderResponse = await Client.GetAsync($"https://meta.fabricmc.net/v2/versions/loader/{Uri.EscapeDataString(version)}", cancellationToken);
        loaderResponse.EnsureSuccessStatusCode();
        using var loaderDocument = JsonDocument.Parse(await loaderResponse.Content.ReadAsStringAsync(cancellationToken));
        var loader = loaderDocument.RootElement.EnumerateArray()
            .FirstOrDefault(item => item.TryGetProperty("loader", out var value) && value.TryGetProperty("stable", out var stable) && stable.GetBoolean());
        if (loader.ValueKind == JsonValueKind.Undefined)
            throw new InvalidOperationException($"No stable Fabric loader is available for Minecraft {version}.");
        var loaderVersion = loader.GetProperty("loader").GetProperty("version").GetString();

        using var installerResponse = await Client.GetAsync("https://meta.fabricmc.net/v2/versions/installer", cancellationToken);
        installerResponse.EnsureSuccessStatusCode();
        using var installerDocument = JsonDocument.Parse(await installerResponse.Content.ReadAsStringAsync(cancellationToken));
        var installer = installerDocument.RootElement.EnumerateArray()
            .FirstOrDefault(item => item.TryGetProperty("stable", out var stable) && stable.GetBoolean());
        if (installer.ValueKind == JsonValueKind.Undefined)
            throw new InvalidOperationException("No stable Fabric installer is currently available.");
        var installerVersion = installer.GetProperty("version").GetString();

        return $"https://meta.fabricmc.net/v2/versions/loader/{Uri.EscapeDataString(version)}/{Uri.EscapeDataString(loaderVersion ?? "")}/{Uri.EscapeDataString(installerVersion ?? "")}/server/jar";
    }
}
