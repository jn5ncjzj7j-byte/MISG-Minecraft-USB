using System.Collections.Concurrent;
using MISG.Host;

namespace MISG.WebHost;

internal sealed class WebHostService
{
    private readonly ProfileStore _store;
    private readonly ConcurrentDictionary<string, ServerRunner> _runners = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ConcurrentDictionary<string, ConcurrentQueue<string>> _consoleHistory = new(StringComparer.Ordinal);

    public event Action? ShutdownRequested;

    public WebHostService()
    {
        PortablePaths.Initialize();
        if (!PortablePaths.HasSavedDestination)
            throw new InvalidOperationException("MISG portable storage was not found. Install Web Only into the MISG folder on the selected drive.");
        _store = new ProfileStore(PortablePaths.Root);
    }

    public IReadOnlyList<WebServerState> GetWebServerState()
    {
        var localAddress = NetworkStatusService.GetLocalAddress();
        return _store.Load().Select(profile =>
        {
            var runner = GetRunner(profile);
            var directory = _store.GetDirectory(profile);
            var running = runner.IsRunning;
            var metrics = running ? runner.GetMetricsSummary() : "Offline";
            var javaPort = profile.Edition.Equals("Java", StringComparison.OrdinalIgnoreCase)
                ? NetworkStatusService.GetServerPort(directory, "Java")
                : null;
            var bedrockEnabled = profile.Edition.Equals("Bedrock", StringComparison.OrdinalIgnoreCase) || profile.BedrockCrossplayEnabled;
            var bedrockPort = bedrockEnabled ? NetworkStatusService.GetServerPort(directory, "Bedrock") : null;
            var javaLocal = javaPort is int jp && localAddress is not null ? $"{localAddress}:{jp}" : null;
            var bedrockLocal = bedrockPort is int bp && localAddress is not null ? $"{localAddress}:{bp}" : null;
            var javaPlayit = javaPort is int jport ? NetworkStatusService.GetPlayitTunnelStatus(jport).Address : null;
            var bedrockPlayit = bedrockPort is int bport ? NetworkStatusService.GetPlayitTunnelStatus(bport).Address : null;
            return new WebServerState(profile.Id, profile.Name, profile.Edition, profile.ServerSoftware, profile.MinecraftVersion, running, metrics,
                javaLocal, javaPlayit, bedrockLocal, bedrockPlayit, bedrockEnabled);
        }).ToList();
    }

    public async Task StartWebServerAsync(string id)
    {
        await _gate.WaitAsync();
        try
        {
            var profile = FindProfile(id);
            var directory = _store.GetDirectory(profile);
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                throw new DirectoryNotFoundException("The server profile folder could not be found.");
            var runner = GetRunner(profile);
            if (runner.IsRunning)
                return;
            string? javaExecutable = null;
            if (profile.Edition.Equals("Java", StringComparison.OrdinalIgnoreCase))
            {
                var requiredMajor = JavaRuntimeManager.GetRequiredMajor(profile.MinecraftVersion);
                if (profile.JavaMajorVersion != requiredMajor)
                {
                    profile.JavaMajorVersion = requiredMajor;
                    _store.Save(profile);
                }
                javaExecutable = await JavaRuntimeManager.EnsureRuntimeAsync(profile.JavaMajorVersion);
            }
            PortAvailabilityChecker.EnsureAvailable(profile, directory);
            runner.Start(profile, directory, profile.Edition != "Java" || profile.EulaAccepted, javaExecutable);
            if (!runner.IsRunning)
                throw new InvalidOperationException("The Minecraft server process did not start.");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task StopWebServerAsync(string id)
    {
        await _gate.WaitAsync();
        try
        {
            var profile = FindProfile(id);
            var runner = GetRunner(profile);
            if (runner.IsRunning)
                await Task.Run(runner.Stop);
        }
        finally
        {
            _gate.Release();
        }
    }

    public IReadOnlyList<string> GetConsoleLines(string id)
    {
        var profile = FindProfile(id);
        var queue = _consoleHistory.GetOrAdd(profile.Id, _ => new ConcurrentQueue<string>());
        return queue.ToArray().TakeLast(500).ToList();
    }

    public async Task<string> CreateBackupAsync(string id)
    {
        var profile = FindProfile(id);
        var runner = GetRunner(profile);
        if (runner.IsRunning)
            throw new InvalidOperationException("Stop the server before creating a world backup.");
        var directory = _store.GetDirectory(profile);
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            throw new DirectoryNotFoundException("The server profile folder could not be found.");
        var path = await Task.Run(() => BackupService.CreateBackup(profile, directory, PortablePaths.Root));
        BackupService.ApplyRetention(profile, PortablePaths.Root, 10);
        return Path.GetFileName(path);
    }

    public Task SendWebServerCommandAsync(string id, string command)
    {
        var profile = FindProfile(id);
        var runner = GetRunner(profile);
        if (!runner.IsRunning)
            throw new InvalidOperationException("The selected server is not running.");
        runner.SendCommand(command);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<string>> GetMinecraftVersionsAsync()
    {
        var releases = await MinecraftServerDownloader.GetReleasesAsync();
        return releases.Select(item => item.Id).ToList();
    }

    public async Task<string> CreateJavaServerAsync(string name, string version, string software)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 48 || name.Any(char.IsControl))
            throw new InvalidDataException("Enter a server name up to 48 characters.");
        var allowed = new[] { "Vanilla", "Paper", "Fabric", "Purpur" };
        var selectedSoftware = allowed.FirstOrDefault(item => item.Equals(software, StringComparison.OrdinalIgnoreCase));
        if (selectedSoftware is null)
            throw new NotSupportedException("Choose Vanilla, Paper, Fabric or Purpur.");
        if (string.IsNullOrWhiteSpace(version) || version.Length > 32 || version.Any(ch => !char.IsLetterOrDigit(ch) && ch != '.' && ch != '-'))
            throw new InvalidDataException("Choose a valid Minecraft release.");
        var releases = await MinecraftServerDownloader.GetReleasesAsync();
        if (!releases.Any(item => item.Id.Equals(version, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("The selected Minecraft release is not available.");
        ServerBuildSelection? build = null;
        if (selectedSoftware.Equals("Paper", StringComparison.OrdinalIgnoreCase) ||
            selectedSoftware.Equals("Fabric", StringComparison.OrdinalIgnoreCase))
            build = await MinecraftServerDownloader.GetBuildSelectionAsync(version, selectedSoftware);
        var downloads = Path.Combine(PortablePaths.Root, "data", "downloads");
        Directory.CreateDirectory(downloads);
        var temporary = Path.Combine(downloads, "server-" + Guid.NewGuid().ToString("N") + ".jar");
        try
        {
            await MinecraftServerDownloader.DownloadAsync(version, selectedSoftware, temporary, null, default, null, build);
            var profile = new ServerProfile
            {
                Name = name.Trim(),
                Edition = "Java",
                ServerSoftware = selectedSoftware,
                MinecraftVersion = version,
                JavaMajorVersion = JavaRuntimeManager.GetRequiredMajor(version),
                EulaAccepted = true
            };
            await _gate.WaitAsync();
            try
            {
                _store.Create(profile, temporary);
            }
            finally
            {
                _gate.Release();
            }
            return profile.Id;
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    public async Task<IReadOnlyList<ModrinthProjectResult>> SearchModrinthAsync(string id, string query, string type)
    {
        var profile = FindProfile(id);
        var plugins = profile.ServerSoftware.Equals("Paper", StringComparison.OrdinalIgnoreCase) ||
                      profile.ServerSoftware.Equals("Purpur", StringComparison.OrdinalIgnoreCase);
        var projectType = plugins ? "plugin" : "mod";
        if (!string.Equals(type, projectType, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(plugins ? "This server supports Paper plugins." : "This server supports mods for its configured loader.");
        var loader = plugins ? "paper" : profile.ServerSoftware.ToLowerInvariant();
        var facets = System.Text.Json.JsonSerializer.Serialize(new[]
        {
            new[] { "project_type:" + projectType },
            new[] { "versions:" + profile.MinecraftVersion },
            new[] { "categories:" + loader }
        });
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MISG-Minecraft-USB/1.0 (Web Modrinth integration)");
        var url = "https://api.modrinth.com/v2/search?query=" + Uri.EscapeDataString(query.Trim()) +
                  "&limit=30&offset=0&facets=" + Uri.EscapeDataString(facets);
        using var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        using var document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var results = new List<ModrinthProjectResult>();
        foreach (var hit in document.RootElement.GetProperty("hits").EnumerateArray())
        {
            results.Add(new ModrinthProjectResult(
                hit.GetProperty("project_id").GetString() ?? "",
                hit.GetProperty("title").GetString() ?? "Unknown project",
                hit.TryGetProperty("description", out var description) ? description.GetString() ?? "" : "",
                hit.TryGetProperty("downloads", out var downloads) ? downloads.GetInt64() : 0,
                hit.TryGetProperty("icon_url", out var icon) ? icon.GetString() ?? "" : ""));
        }
        return results;
    }

    public async Task<string> InstallModrinthProjectAsync(string id, string projectId, string type)
    {
        if (string.IsNullOrWhiteSpace(projectId) || projectId.Length > 64 || projectId.Any(ch => !char.IsLetterOrDigit(ch) && ch != '_' && ch != '-'))
            throw new InvalidDataException("Invalid Modrinth project ID.");
        var profile = FindProfile(id);
        if (GetRunner(profile).IsRunning)
            throw new InvalidOperationException("Stop the server before installing mods or plugins.");
        var directory = _store.GetDirectory(profile);
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            throw new DirectoryNotFoundException("The server profile folder could not be found.");
        var plugins = profile.ServerSoftware.Equals("Paper", StringComparison.OrdinalIgnoreCase) ||
                      profile.ServerSoftware.Equals("Purpur", StringComparison.OrdinalIgnoreCase);
        var expectedType = plugins ? "plugin" : "mod";
        if (!string.Equals(type, expectedType, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(plugins ? "This server supports Paper plugins." : "This server supports mods for its configured loader.");
        var loader = plugins ? "paper" : profile.ServerSoftware.ToLowerInvariant();
        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MISG-Minecraft-USB/1.0 (Web Modrinth integration)");
        var versionsUrl = "https://api.modrinth.com/v2/project/" + Uri.EscapeDataString(projectId) +
                          "/version?game_versions=" + Uri.EscapeDataString(System.Text.Json.JsonSerializer.Serialize(new[] { profile.MinecraftVersion })) +
                          "&loaders=" + Uri.EscapeDataString(System.Text.Json.JsonSerializer.Serialize(new[] { loader }));
        using var versionsResponse = await client.GetAsync(versionsUrl);
        versionsResponse.EnsureSuccessStatusCode();
        using var versionsDocument = System.Text.Json.JsonDocument.Parse(await versionsResponse.Content.ReadAsStringAsync());
        var version = versionsDocument.RootElement.EnumerateArray()
            .OrderByDescending(item => item.TryGetProperty("date_published", out var date) ? date.GetDateTime() : DateTime.MinValue)
            .FirstOrDefault();
        if (version.ValueKind == System.Text.Json.JsonValueKind.Undefined)
            throw new InvalidOperationException("No compatible release was found for this Minecraft version and loader.");
        var file = version.GetProperty("files").EnumerateArray()
            .FirstOrDefault(item => item.TryGetProperty("primary", out var primary) && primary.GetBoolean());
        if (file.ValueKind == System.Text.Json.JsonValueKind.Undefined)
            file = version.GetProperty("files").EnumerateArray().FirstOrDefault();
        if (file.ValueKind == System.Text.Json.JsonValueKind.Undefined)
            throw new InvalidDataException("The Modrinth release does not contain a downloadable file.");
        var downloadUrl = file.GetProperty("url").GetString() ?? "";
        if (!Uri.TryCreate(downloadUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.Host != "cdn.modrinth.com")
            throw new InvalidDataException("Modrinth returned an untrusted download URL.");
        var fileName = file.GetProperty("filename").GetString() ?? "";
        fileName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(fileName) || !fileName.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The selected Modrinth file is not a JAR.");
        var targetDirectory = Path.Combine(directory, plugins ? "plugins" : "mods");
        Directory.CreateDirectory(targetDirectory);
        var destination = Path.GetFullPath(Path.Combine(targetDirectory, fileName));
        var safeRoot = Path.GetFullPath(targetDirectory) + Path.DirectorySeparatorChar;
        if (!destination.StartsWith(safeRoot, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Invalid download filename.");
        using var download = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
        download.EnsureSuccessStatusCode();
        if (download.Content.Headers.ContentLength is long length && length > 512L * 1024 * 1024)
            throw new InvalidDataException("The selected file exceeds the 512 MB limit.");
        await using var input = await download.Content.ReadAsStreamAsync();
        await using var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);
        await input.CopyToAsync(output);
        return fileName;
    }

    public void ShutdownWebOnly() => ShutdownRequested?.Invoke();

    private ServerProfile FindProfile(string id)
    {
        return _store.Load().FirstOrDefault(profile => profile.Id == id)
            ?? throw new InvalidOperationException("Server profile not found.");
    }

    private ServerRunner GetRunner(ServerProfile profile)
    {
        return _runners.GetOrAdd(profile.Id, _ =>
        {
            var runner = new ServerRunner();
            runner.Output += line =>
            {
                var history = _consoleHistory.GetOrAdd(profile.Id, _ => new ConcurrentQueue<string>());
                history.Enqueue(DateTime.Now.ToString("HH:mm:ss") + " " + line);
                while (history.Count > 500 && history.TryDequeue(out _)) { }
                PlayerHistoryService.RecordOutput(profile, line, PortablePaths.Root);
            };
            return runner;
        });
    }
}

internal sealed record WebServerState(string Id, string Name, string Edition, string ServerSoftware, string Version, bool Running, string Metrics, string? JavaLocalAddress, string? JavaPlayitAddress, string? BedrockLocalAddress, string? BedrockPlayitAddress, bool BedrockEnabled);

internal sealed record ModrinthProjectResult(string Id, string Title, string Description, long Downloads, string IconUrl);
