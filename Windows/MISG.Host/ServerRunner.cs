using System.Diagnostics;

namespace MISG.Host;

public sealed class ServerRunner
{
    private Process? _process;
    public bool StopRequested { get; private set; }
    public int? ExitCode { get; private set; }
    public DateTime StartedAt { get; private set; }
    private readonly ServerMetrics _metrics = new();
    private string _serverSoftware = "";
    private DateTime _lastMetricsRequest = DateTime.MinValue;
    public bool IsRunning => _process is { HasExited: false };
    public event Action<string>? Output;
    public event Action<bool>? StateChanged;

    public void Start(ServerProfile profile, string directory, bool acceptEula, string? javaExecutable = null)
    {
        if (IsRunning)
            throw new InvalidOperationException("A server is already running.");

        var executablePath = Path.Combine(directory, profile.Executable.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(executablePath))
            throw new FileNotFoundException("The server file could not be found.", executablePath);

        if (profile.Edition == "Java" && (!acceptEula || !profile.EulaAccepted))
            throw new InvalidOperationException("Accept the Minecraft EULA in the setup wizard before starting this server.");

        if (profile.Edition == "Java")
            File.WriteAllText(Path.Combine(directory, "eula.txt"), "eula=true" + Environment.NewLine);

        var start = new ProcessStartInfo
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true
        };

        if (profile.Edition == "Java")
        {
            if (string.IsNullOrWhiteSpace(javaExecutable) || !File.Exists(javaExecutable))
                throw new FileNotFoundException("The portable Java runtime could not be found.", javaExecutable);
            start.FileName = javaExecutable;
            var minRam = profile.MinRamMb < 512 ? 512 : profile.MinRamMb;
            var maxRam = profile.MaxRamMb < minRam ? minRam : profile.MaxRamMb;
            if (maxRam > 65536)
                throw new InvalidOperationException("Maximum RAM cannot exceed 65536 MB.");
            var usesArgumentFile = profile.ServerSoftware.Equals("Forge", StringComparison.OrdinalIgnoreCase) ||
                                   profile.ServerSoftware.Equals("NeoForge", StringComparison.OrdinalIgnoreCase);
            if (usesArgumentFile && File.Exists(Path.Combine(directory, "user_jvm_args.txt")))
                start.ArgumentList.Add("@user_jvm_args.txt");
            start.ArgumentList.Add("-Xms" + minRam + "M");
            start.ArgumentList.Add("-Xmx" + maxRam + "M");
            foreach (var argument in profile.ExtraJvmArgs.Split(" ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                start.ArgumentList.Add(argument);
            if (usesArgumentFile)
                start.ArgumentList.Add("@" + profile.Executable.Replace('/', Path.DirectorySeparatorChar));
            else
            {
                start.ArgumentList.Add("-jar");
                start.ArgumentList.Add(executablePath);
            }
            start.ArgumentList.Add("nogui");
        }
        else
        {
            start.FileName = executablePath;
        }

        StopRequested = false;
        ExitCode = null;
        _serverSoftware = profile.ServerSoftware;
        StartedAt = DateTime.Now;
        _process = new Process { StartInfo = start, EnableRaisingEvents = true };
        _process.OutputDataReceived += (_, e) => { if (e.Data is not null) { _metrics.ObserveOutput(e.Data); Output?.Invoke(e.Data); } };
        _process.ErrorDataReceived += (_, e) => { if (e.Data is not null) { _metrics.ObserveOutput(e.Data); Output?.Invoke(e.Data); } };
        _process.Exited += (_, _) =>
        {
            try { ExitCode = _process?.ExitCode; } catch { }
            StateChanged?.Invoke(false);
        };
        if (!_process.Start())
            throw new InvalidOperationException("Windows could not start the server process.");
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
        StateChanged?.Invoke(true);
        Output?.Invoke("Server process started.");
    }

    public void SendCommand(string command)
    {
        if (!IsRunning || _process is null)
            throw new InvalidOperationException("No server is running.");
        _process.StandardInput.WriteLine(command);
        _process.StandardInput.Flush();
    }

    public void RequestMetrics()
    {
        if (!IsRunning || !(_serverSoftware.Equals("Paper", StringComparison.OrdinalIgnoreCase) || _serverSoftware.Equals("Purpur", StringComparison.OrdinalIgnoreCase)))
            return;
        if (DateTime.UtcNow - _lastMetricsRequest < TimeSpan.FromSeconds(30))
            return;
        _lastMetricsRequest = DateTime.UtcNow;
        try { SendCommand("tps"); } catch { }
    }

    public string GetMetricsSummary()
    {
        if (!IsRunning || _process is null)
            return "Offline";
        return _metrics.GetSummary(_process, StartedAt);
    }

    public void Stop()
    {
        if (!IsRunning || _process is null)
            return;
        StopRequested = true;
        try
        {
            _process.StandardInput.WriteLine("stop");
            _process.StandardInput.Flush();
            if (!_process.WaitForExit(15000))
                Output?.Invoke("Server has not exited yet. Leave the USB connected.");
        }
        catch (Exception ex)
        {
            Output?.Invoke("Stop request failed: " + ex.Message);
        }
    }
}
