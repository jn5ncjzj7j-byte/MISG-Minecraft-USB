using System.Diagnostics;

namespace MISG.Host;

public sealed class ServerMetrics
{
    private TimeSpan _lastCpu;
    private DateTime _lastSample = DateTime.UtcNow;

    public string GetSummary(Process process, DateTime startedAt)
    {
        if (process.HasExited)
            return "Offline";
        var memoryMb = process.WorkingSet64 / 1024d / 1024d;
        var now = DateTime.UtcNow;
        var cpuNow = process.TotalProcessorTime;
        var elapsed = Math.Max(1, (now - _lastSample).TotalMilliseconds);
        var cpuDelta = Math.Max(0, (cpuNow - _lastCpu).TotalMilliseconds);
        var cpuPercent = Math.Clamp(cpuDelta / elapsed / Environment.ProcessorCount * 100d, 0, 100);
        _lastCpu = cpuNow;
        _lastSample = now;
        var uptime = DateTime.Now - startedAt;
        return "RAM " + memoryMb.ToString("F0") + " MB · CPU " + cpuPercent.ToString("F1") + "% · Uptime " + uptime.ToString(@"d\.hh\:mm\:ss");
    }
}
