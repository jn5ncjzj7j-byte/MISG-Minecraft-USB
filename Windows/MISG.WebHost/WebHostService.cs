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
            return new WebServerState(profile.Id, profile.Name, profile.Edition, profile.MinecraftVersion, running, metrics,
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

internal sealed record WebServerState(string Id, string Name, string Edition, string Version, bool Running, string Metrics, string? JavaLocalAddress, string? JavaPlayitAddress, string? BedrockLocalAddress, string? BedrockPlayitAddress, bool BedrockEnabled);
