using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace MISG.Host;

public sealed record BedrockDownloadResult(string ExecutablePath, string ExtractedDirectory, string Version, string Sha256);

public static class BedrockServerDownloader
{
    private const string LinksEndpoint = "https://net-secondary.web.minecraft-services.net/api/v1.0/download/links";
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromMinutes(15) };

    public static async Task<BedrockDownloadResult> DownloadLatestAsync(string downloadsRoot, Action<string>? progress = null, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(downloadsRoot);
        progress?.Invoke("Checking the official Minecraft Bedrock download service...");
        using var metadataResponse = await Client.GetAsync(LinksEndpoint, cancellationToken);
        metadataResponse.EnsureSuccessStatusCode();
        using var metadata = JsonDocument.Parse(await metadataResponse.Content.ReadAsStringAsync(cancellationToken));
        var links = metadata.RootElement.GetProperty("result").GetProperty("links");
        var link = links.EnumerateArray().FirstOrDefault(item =>
            item.TryGetProperty("downloadType", out var type) && type.GetString() == "serverBedrockWindows");
        if (link.ValueKind == JsonValueKind.Undefined)
            throw new InvalidOperationException("The official service did not return a Windows Bedrock server download.");
        var url = link.GetProperty("downloadUrl").GetString() ?? "";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !uri.Host.Equals("www.minecraft.net", StringComparison.OrdinalIgnoreCase) ||
            !uri.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The official service returned an unexpected Bedrock download URL.");

        var version = Path.GetFileNameWithoutExtension(uri.AbsolutePath).Replace("bedrock-server-", "", StringComparison.OrdinalIgnoreCase);
        var extractedDirectory = Path.Combine(downloadsRoot, "bedrock-" + Guid.NewGuid().ToString("N"));
        var archivePath = extractedDirectory + ".zip";
        Directory.CreateDirectory(extractedDirectory);
        try
        {
            progress?.Invoke("Downloading official Bedrock Dedicated Server " + version + "...");
            using (var response = await Client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
            {
                response.EnsureSuccessStatusCode();
                await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
                await using var output = new FileStream(archivePath, FileMode.Create, FileAccess.Write, FileShare.None);
                await input.CopyToAsync(output, cancellationToken);
            }

            string hash;
            await using (var stream = File.OpenRead(archivePath))
                hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken)).ToLowerInvariant();

            progress?.Invoke("Extracting Bedrock server files on the USB...");
            ZipFile.ExtractToDirectory(archivePath, extractedDirectory);
            var executable = Directory.EnumerateFiles(extractedDirectory, "bedrock_server.exe", SearchOption.AllDirectories).FirstOrDefault();
            if (executable is null)
                throw new InvalidDataException("The downloaded archive did not contain bedrock_server.exe.");
            File.WriteAllText(Path.Combine(extractedDirectory, "misg-download.sha256"), hash);
            progress?.Invoke("Downloaded the official Bedrock archive. SHA-256 recorded: " + hash);
            return new BedrockDownloadResult(executable, extractedDirectory, version, hash);
        }
        catch
        {
            if (Directory.Exists(extractedDirectory))
                Directory.Delete(extractedDirectory, true);
            throw;
        }
        finally
        {
            if (File.Exists(archivePath))
                File.Delete(archivePath);
        }
    }
}
